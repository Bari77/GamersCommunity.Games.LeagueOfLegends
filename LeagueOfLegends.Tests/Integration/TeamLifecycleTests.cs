using System.Text.Json;
using GamersCommunity.Core.AccountData;
using GamersCommunity.Core.Enums;
using GamersCommunity.Core.Exceptions;
using GamersCommunity.Core.Tests;
using LeagueOfLegends.Database.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LeagueOfLegends.Tests.Integration;

/// <summary>
/// Walks through the screens as two players would, so every query and write runs on SQL Server.
/// </summary>
[Collection(ConsumerCollection.Name)]
public class TeamLifecycleTests(ConsumerFixture consumer)
{
    private const int MidLane = 3;
    private const int JungleLane = 2;
    private static int _nextUser = 100;

    [IntegrationFact]
    public async Task Player_sheet_is_saved_and_found()
    {
        var (caller, player) = await LoadPlayerAsync();

        var sheet = await consumer.SendAsync("Players", "Update", new
        {
            gameName = "Hide on bush",
            tagLine = "kr1",
            idRegion = 4,
            idPrimaryLane = MidLane,
            secondaryLaneIds = new[] { JungleLane },
            solo = new { tier = "challenger", lp = 1247 },
            champions = new[] { new { idChampion = 2, kind = "main" } },
            presentationIrl = "<p>Éowyn</p><script>x</script>",
        }, caller, player);
        Assert.Equal("KR1", sheet.GetProperty("tagLine").GetString());
        Assert.Equal("<p>Éowyn</p>", sheet.GetProperty("presentationIrl").GetString());

        var found = await consumer.SendAsync("Players", "Search", new
        {
            query = "Hide#KR1",
            idRegion = 4,
            idLane = MidLane,
            minSoloTier = "diamond",
            lookingForTeam = true,
            beforeCreationDate = DateTime.UtcNow.AddMinutes(1),
            beforePublicId = Guid.NewGuid(),
            take = 5,
        });
        Assert.Equal([player], Ids(found.GetProperty("items")));

        var feed = await consumer.SendAsync("HomeFeed", "Get");
        Assert.Contains(player, Ids(feed.GetProperty("latestPlayers")));
        Assert.NotEqual(0, (await consumer.SendAsync("Players", "Options")).GetProperty("champions").GetArrayLength());
    }

    [IntegrationFact]
    public async Task Player_media_follow_their_lifecycle()
    {
        var (caller, player) = await LoadPlayerAsync();

        foreach (var resource in new[] { "PlayerPictures", "PlayerVideos", "PlayerStreams" })
        {
            var created = Id(await consumer.SendAsync(resource, "Create", new { url = "https://example.test/a", caption = "é", share = false }, caller));
            Assert.Empty(Ids(await consumer.SendAsync(resource, "List", new { playerPublicId = player })));
            await consumer.SendAsync(resource, "Update", new { share = true }, caller, created);
            Assert.Equal([created], Ids(await consumer.SendAsync(resource, "List", new { playerPublicId = player })));
            await consumer.SendAsync(resource, "Delete", null, caller, created);
            Assert.Empty(Ids(await consumer.SendAsync(resource, "List", new { playerPublicId = player }, caller)));
        }
    }

    /// <summary>
    /// The player leaves something in every table of the game, so that every foreign key is met on SQL Server.
    /// </summary>
    [IntegrationFact]
    public async Task Deleted_account_takes_everything_but_the_team()
    {
        var (captain, captainId) = await LoadPlayerAsync();
        var (coach, _) = await LoadPlayerAsync();
        var (player, playerId) = await LoadPlayerAsync();
        await consumer.SendAsync("Players", "Update", new
        {
            gameName = "Gone",
            tagLine = "kr1",
            idRegion = 4,
            idPrimaryLane = MidLane,
            secondaryLaneIds = new[] { JungleLane },
            champions = new[] { new { idChampion = 2, kind = "main" } },
        }, captain, captainId);
        await consumer.SendAsync("Players", "Update", new { gameName = "Next", tagLine = "kr1", idRegion = 4 }, player, playerId);
        var team = Id(await consumer.SendAsync("Teams", "Create", new { entitled = "Orphans", tag = "orp" }, captain));
        var empty = Id(await consumer.SendAsync("Teams", "Create", new { entitled = "Emptied", tag = "emp" }, captain));
        await JoinAsync(team, "coach", coach, captain);
        await JoinAsync(team, "player", player, captain);
        var kept = Id(await consumer.SendAsync("GamePosts", "Create", new { teamPublicId = team, body = "<p>kept</p>" }, player));
        await consumer.SendAsync("GamePosts", "Moderate", new { publicId = kept, approve = true }, captain);
        await consumer.SendAsync("GamePosts", "Create", new { teamPublicId = team, body = "<p>gone</p>" }, captain);
        await consumer.SendAsync("TeamLinks", "Create", new { teamPublicId = empty, url = "https://example.test/1", label = "One" }, captain);
        await consumer.SendAsync("LfgAds", "Create", new { body = "Orphans need a jungler", teamPublicId = team }, captain);
        foreach (var resource in new[] { "PlayerPictures", "PlayerVideos", "PlayerStreams" })
            await consumer.SendAsync(resource, "Create", new { url = "https://example.test/a", caption = "é", share = true }, captain);

        var export = (await AccountDataAsync(AccountDataBus.ExportAction, captain)).GetRawText();
        foreach (var expected in new[] { "Gone", "jungle", "Orphans", "gone", "need a jungler", "example.test" })
            Assert.Contains(expected, export, StringComparison.Ordinal);
        Assert.DoesNotContain("kept", export, StringComparison.Ordinal);
        var led = (await AccountDataAsync(AccountDataBus.LeadershipsAction, captain)).EnumerateArray()
            .ToDictionary(l => l.GetProperty("group").GetString()!, l => l.TryGetProperty("successor", out var next) ? next.GetString() : null);
        Assert.Equal("Next", led["Orphans"]);
        Assert.Null(led["Emptied"]);

        await consumer.PublishUserDeletedAsync(captain, PlatformStub.UserOf(captain));

        for (var attempt = 0; attempt < 50 && (await AccountDataAsync(AccountDataBus.ExportAction, captain)).ValueKind != JsonValueKind.Null; attempt++)
            await Task.Delay(200);
        Assert.Equal(JsonValueKind.Null, (await AccountDataAsync(AccountDataBus.ExportAction, captain)).ValueKind);
        var sheet = await consumer.SendAsync("Teams", "Get", null, player, team);
        Assert.Equal("captain", sheet.GetProperty("viewerRank").GetString());
        Assert.Equal(2, sheet.GetProperty("members").GetArrayLength());
        Assert.Equal([kept], Ids((await WallAsync(team)).GetProperty("items")));
        await Assert.ThrowsAsync<RpcException>(() => consumer.SendAsync("Teams", "Get", publicId: empty));
        await Assert.ThrowsAsync<RpcException>(() => consumer.SendAsync("Players", "Get", publicId: captainId));
    }

    [IntegrationFact]
    public async Task Team_lives_from_creation_to_disband()
    {
        var (captain, captainId) = await LoadPlayerAsync();
        var (recruit, recruitId) = await LoadPlayerAsync();
        var created = await consumer.SendAsync("Teams", "Create", new { entitled = "Fellowship", tag = "fel" }, captain);
        var team = Id(created);
        Assert.Equal("captain", created.GetProperty("viewerRank").GetString());
        Assert.Equal([team], Ids(await consumer.SendAsync("Teams", "ListPostable", caller: captain)));

        // Application, then roster.
        var application = Id(await consumer.SendAsync(
            "TeamApplications", "Create", new { teamPublicId = team, message = "Hi", soughtRank = "player", idLane = JungleLane }, recruit));
        Assert.Equal([application], Ids(await consumer.SendAsync("TeamApplications", "ListMine", caller: recruit)));
        Assert.Equal([application], Ids(await consumer.SendAsync("TeamApplications", "List", new { teamPublicId = team }, captain)));
        await consumer.SendAsync("TeamApplications", "Review", new { publicId = application, accept = true }, captain);
        await consumer.SendAsync("Teams", "SetRoster", new { teamPublicId = team, playerPublicId = recruitId, idLane = MidLane, rosterKind = "main" }, captain);
        var sheet = await consumer.SendAsync("Teams", "Get", publicId: team);
        var member = Assert.Single(sheet.GetProperty("members").EnumerateArray(), m => m.GetProperty("playerPublicId").GetGuid() == recruitId);
        Assert.Equal("main", member.GetProperty("rosterKind").GetString());
        Assert.Equal("mid", member.GetProperty("laneCode").GetString());
        Assert.Equal([team], Ids(await consumer.SendAsync("Teams", "ListByPlayer", new { playerPublicId = recruitId })));

        var found = await consumer.SendAsync("Teams", "Search", new
        {
            query = "Fellow",
            minMembers = 2,
            idMissingLane = JungleLane,
            openRoster = true,
            beforeCreationDate = DateTime.UtcNow.AddMinutes(1),
            beforePublicId = Guid.NewGuid(),
        });
        Assert.Equal([team], Ids(found.GetProperty("items")));

        // Wall: a player's post waits for the captain.
        var post = Id(await consumer.SendAsync("GamePosts", "Create", new { teamPublicId = team, body = "<p>gg</p>" }, recruit));
        Assert.Empty(Ids((await WallAsync(team)).GetProperty("items")));
        Assert.Equal([post], Ids((await consumer.SendAsync("GamePosts", "ListPending", new { teamPublicId = team }, captain)).GetProperty("items")));
        await consumer.SendAsync("GamePosts", "Moderate", new { publicId = post, approve = true }, captain);
        Assert.Equal([post], Ids((await WallAsync(team)).GetProperty("items")));
        await consumer.SendAsync("GamePosts", "Update", new { publicId = post, body = "<p>wp</p>" }, recruit);
        await consumer.SendAsync("GamePosts", "Delete", new { publicId = post }, recruit);

        // A moderator has no sheet here, and still removes what a stranger cannot.
        var (stranger, _) = await LoadPlayerAsync();
        var insult = Id(await consumer.SendAsync("GamePosts", "Create", new { teamPublicId = team, body = "<p>insult</p>" }, captain));
        var refused = await Assert.ThrowsAsync<RpcException>(() => consumer.SendAsync("GamePosts", "Delete", new { publicId = insult }, stranger));
        Assert.Equal("FORBIDDEN", refused.Code);
        await consumer.SendAsync("GamePosts", "Delete", new { publicId = insult, rule = "harassment", explanation = "Insults a player" }, PlatformStub.Moderator);
        Assert.Empty(Ids((await WallAsync(team)).GetProperty("items")));

        // Links.
        var first = Id(await consumer.SendAsync("TeamLinks", "Create", new { teamPublicId = team, url = "https://example.test/1", label = "One" }, captain));
        var second = Id(await consumer.SendAsync("TeamLinks", "Create", new { teamPublicId = team, url = "https://example.test/2", label = "Two" }, captain));
        await consumer.SendAsync("TeamLinks", "Reorder", new { teamPublicId = team, publicIds = new[] { second, first } }, captain);
        await consumer.SendAsync("TeamLinks", "Update", new { label = "Deux" }, captain, second);
        Assert.Equal([second, first], Ids(await consumer.SendAsync("TeamLinks", "List", new { teamPublicId = team })));
        await consumer.SendAsync("TeamLinks", "Delete", null, captain, first);

        // Recruitment ad, published to the realtime queue.
        var ad = Id(await consumer.SendAsync("LfgAds", "Create", new { body = "Need a jungler", teamPublicId = team, idLane = JungleLane }, captain));
        Assert.Contains(ad, Ids(await consumer.SendAsync("LfgAds", "ListRecent", new { kind = "team" })));
        Assert.Contains(ad, Ids(await consumer.SendAsync("LfgAds", "ListBefore", new { kind = "team", beforeCreationDate = DateTime.UtcNow.AddMinutes(1), beforePublicId = Guid.NewGuid() })));
        Assert.Equal([ad], Ids((await consumer.SendAsync("LfgAds", "Search", new { kind = "team", query = "jungler", idLane = JungleLane })).GetProperty("items")));

        refused = await Assert.ThrowsAsync<RpcException>(() => consumer.SendAsync("LfgAds", "Delete", new { publicId = ad }, stranger));
        Assert.Equal("FORBIDDEN", refused.Code);
        await consumer.SendAsync("LfgAds", "Report", new { publicId = ad }, stranger);
        Assert.Contains("Reports.Create", await consumer.PlatformCallsAsync());
        await consumer.SendAsync("LfgAds", "Delete", new { publicId = ad, rule = "harassment", explanation = "Insults a player" }, PlatformStub.Moderator);
        var deleted = Assert.Single((await consumer.SendAsync("LfgAds", "ListRecent", new { kind = "team" })).EnumerateArray(), a => Id(a) == ad);
        Assert.True(deleted.GetProperty("isDeleted").GetBoolean());
        Assert.Equal("", deleted.GetProperty("body").GetString());
        Assert.Empty(Ids((await consumer.SendAsync("LfgAds", "Search", new { kind = "team", query = "jungler" })).GetProperty("items")));

        // Handover, departure, end.
        await consumer.SendAsync("Teams", "Update", new { sentence = "Hello", tag = "FEL" }, captain, team);
        await consumer.SendAsync("Teams", "TransferCaptaincy", new { teamPublicId = team, playerPublicId = recruitId }, captain);
        await consumer.SendAsync("Teams", "SetRank", new { teamPublicId = team, playerPublicId = captainId, rank = "coach" }, recruit);
        await consumer.SendAsync("Teams", "Leave", new { teamPublicId = team, playerPublicId = captainId }, captain);
        await consumer.SendAsync("Teams", "Disband", new { teamPublicId = team, confirmation = $"Fellowship#{created.GetProperty("discriminator").GetString()}" }, recruit);
        var gone = await Assert.ThrowsAsync<RpcException>(() => consumer.SendAsync("Teams", "Get", publicId: team));
        Assert.Equal("TEAM_NOT_FOUND", gone.Code);
        Assert.Contains("Users.Sanctions", await consumer.PlatformCallsAsync());
        Assert.Contains("Conversations.DELETE_GUILD", await consumer.PlatformCallsAsync());
    }

    [IntegrationFact]
    public async Task A_player_cannot_take_the_account_of_another()
    {
        var (victim, attacker) = (Guid.NewGuid(), Guid.NewGuid());
        var claim = new { platformUserId = 1, platformUserPublicId = PlatformStub.UserOf(victim) };

        var stolen = await consumer.SendAsync("Players", "Load", claim, attacker);
        Assert.Equal(PlatformStub.UserOf(attacker), PlatformUser(stolen));

        // A sheet linked to the wrong account before the check existed gives it back to its owner, sheet or not.
        await LinkAsync(attacker, PlatformStub.UserOf(victim));
        Assert.Equal(PlatformStub.UserOf(victim), PlatformUser(await consumer.SendAsync("Players", "Load", claim, victim)));
        Assert.Equal(PlatformStub.UserOf(attacker), PlatformUser(await consumer.SendAsync("Players", "Load", claim, attacker)));

        await LinkAsync(victim, null);
        await LinkAsync(attacker, PlatformStub.UserOf(victim));
        Assert.Equal(PlatformStub.UserOf(victim), PlatformUser(await consumer.SendAsync("Players", "Load", claim, victim)));
    }

    private Task<JsonElement> AccountDataAsync(string action, Guid caller) =>
        consumer.SendAsync(AccountDataBus.Resource, action, caller: caller, type: BusServiceTypeEnum.INFRA);

    private async Task JoinAsync(Guid team, string rank, Guid caller, Guid reviewer)
    {
        var application = Id(await consumer.SendAsync(
            "TeamApplications", "Create", new { teamPublicId = team, message = "Hi", soughtRank = rank, idLane = rank == "player" ? JungleLane : (int?)null }, caller));
        await consumer.SendAsync("TeamApplications", "Review", new { publicId = application, accept = true }, reviewer);
    }

    private async Task<(Guid Caller, Guid Player)> LoadPlayerAsync()
    {
        var caller = Guid.NewGuid();
        var sheet = await consumer.SendAsync(
            "Players",
            "Load",
            new { platformUserId = Interlocked.Increment(ref _nextUser), platformUserPublicId = Guid.NewGuid() },
            caller);
        return (caller, Id(sheet));
    }

    private Task<JsonElement> WallAsync(Guid team) => consumer.SendAsync("GamePosts", "ListTeamWall", new
    {
        teamPublicId = team,
        beforeCreationDate = DateTime.UtcNow.AddMinutes(1),
        beforePublicId = Guid.NewGuid(),
    });

    private async Task LinkAsync(Guid caller, Guid? platformUser)
    {
        await using var scope = consumer.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<LeagueOfLegendsDbContext>().Players
            .Where(p => p.IdKeycloak == caller)
            .ExecuteUpdateAsync(set => set.SetProperty(p => p.PlatformUserPublicId, platformUser));
    }

    private static Guid PlatformUser(JsonElement sheet) => sheet.GetProperty("platformUserPublicId").GetGuid();

    private static Guid Id(JsonElement item) => item.GetProperty("publicId").GetGuid();

    private static Guid[] Ids(JsonElement items) => [.. items.EnumerateArray().Select(Id)];
}
