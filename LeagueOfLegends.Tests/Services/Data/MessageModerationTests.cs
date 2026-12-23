using GamersCommunity.Core.Enums;
using GamersCommunity.Core.Exceptions;
using GamersCommunity.Core.Platform;
using GamersCommunity.Core.Rabbit;
using GamersCommunity.Core.Realtime;
using GamersCommunity.Core.Serialization;
using GamersCommunity.Core.Services;
using LeagueOfLegends.Consumer.Realtime;
using LeagueOfLegends.Consumer.Services.Data;
using LeagueOfLegends.Database.Context;
using LeagueOfLegends.Database.Models;
using Microsoft.EntityFrameworkCore;
using Serilog.Core;
using Xunit;

namespace LeagueOfLegends.Tests.Services.Data;

/// <summary>
/// Who may take a message off the team walls and the public chats.
/// </summary>
public sealed class MessageModerationTests : IPlatformModeratorsClient, IRealtimeEventPublisher, IDisposable
{
    private const int Author = 1;
    private const int Staff = 2;
    private const int Member = 3;
    private const int Stranger = 4;

    private static readonly Guid Moderator = Guid.NewGuid();
    private static readonly Guid Post = Guid.NewGuid();
    private static readonly Guid Ad = Guid.NewGuid();

    private readonly LeagueOfLegendsDbContext _context = new(
        new DbContextOptionsBuilder<LeagueOfLegendsDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private readonly List<object> _published = [];
    private string? _askedGame;

    public MessageModerationTests()
    {
        _context.TeamRanks.AddRange(TeamRankCodes.All.Select((code, i) => new TeamRank { Id = i + 1, Code = code }));
        _context.Teams.Add(new Team { Id = 1, Entitled = "Karmine", Discriminator = "0001", IdCaptain = 2 });
        AddMember(Author, TeamRankCodes.Player);
        AddMember(Staff, TeamRankCodes.Coach);
        AddMember(Member, TeamRankCodes.Player);
        _context.Players.Add(new Player { Id = Stranger, IdKeycloak = KeycloakOf(Stranger) });
        _context.GamePosts.Add(new GamePost { Id = 1, PublicId = Post, IdPlayer = Author, IdTeam = 1, Body = "insult" });
        _context.LfgAds.Add(new LfgAd
        {
            Id = 1,
            PublicId = Ad,
            IdPlayer = Author,
            Kind = LfgAdKinds.Player,
            Title = "",
            Body = "insult",
            ExpiresAt = DateTime.UtcNow.AddDays(1),
            IsActive = true,
        });
        _context.SaveChanges();
    }

    public void Dispose() => _context.Dispose();

    Task IPlatformModeratorsClient.EnsureGameModeratorAsync(BusMessage message, string gameId, CancellationToken ct)
    {
        _askedGame = gameId;
        return message.Caller?.Subject == Moderator.ToString()
            ? Task.CompletedTask
            : throw new ForbiddenException("FORBIDDEN", "Moderator role required");
    }

    Task IRealtimeEventPublisher.PublishAsync<T>(T payload, CancellationToken ct)
    {
        _published.Add(payload!);
        return Task.CompletedTask;
    }

    [Fact]
    public async Task A_moderator_without_a_sheet_deletes_any_post()
    {
        await DeletePostAsync(Moderator);

        Assert.Empty(_context.GamePosts);
        Assert.Equal(RealtimeGames.LeagueOfLegends, _askedGame);
    }

    [Theory]
    [InlineData(Author)]
    [InlineData(Staff)]
    public async Task Author_and_team_staff_delete_a_post_without_asking_the_platform(int player)
    {
        await DeletePostAsync(KeycloakOf(player));

        Assert.Empty(_context.GamePosts);
        Assert.Null(_askedGame);
    }

    [Theory]
    [InlineData(Member)]
    [InlineData(Stranger)]
    public async Task Other_players_cannot_delete_a_post(int player)
    {
        await Assert.ThrowsAsync<ForbiddenException>(() => DeletePostAsync(KeycloakOf(player)));

        Assert.Single(_context.GamePosts);
    }

    [Fact]
    public async Task A_moderator_takes_a_chat_message_off_for_everyone()
    {
        await DeleteAdAsync(Moderator);

        // Kept, so that deleting it does not reset its author's cooldown.
        Assert.False(Assert.Single(_context.LfgAds).IsActive);
        var deleted = Assert.IsType<LfgMessageDeletedRealtimeEvent>(Assert.Single(_published));
        Assert.Equal((Ad, LfgAdKinds.Player), (deleted.Message.PublicId, deleted.Message.Kind));
        await Assert.ThrowsAsync<NotFoundException>(() => DeleteAdAsync(Moderator));
    }

    [Theory]
    [InlineData(Staff)]
    [InlineData(Stranger)]
    public async Task Players_cannot_delete_a_chat_message(int player)
    {
        await Assert.ThrowsAsync<ForbiddenException>(() => DeleteAdAsync(KeycloakOf(player)));

        Assert.True(Assert.Single(_context.LfgAds).IsActive);
        Assert.Empty(_published);
    }

    private static Guid KeycloakOf(int player) => new(player, 0, 0, new byte[8]);

    private Task DeletePostAsync(Guid caller) => SendAsync(new GamePostsService(_context, null!, this, Logger.None), Post, caller);

    private Task DeleteAdAsync(Guid caller) => SendAsync(new LfgAdsService(_context, this, null!, this, Logger.None), Ad, caller);

    private static Task<string> SendAsync(IBusService service, Guid publicId, Guid caller) => service.HandleAsync(new BusMessage
    {
        Type = BusServiceTypeEnum.DATA,
        Resource = service.Resource,
        Action = "Delete",
        Data = JsonSafe.Serialize(new { publicId }),
        Caller = new CallerIdentity { Subject = caller.ToString() },
    });

    private void AddMember(int id, string rank)
    {
        _context.Players.Add(new Player { Id = id, IdKeycloak = KeycloakOf(id) });
        _context.TeamMembers.Add(new TeamMember
        {
            Id = id,
            IdTeam = 1,
            IdPlayer = id,
            IdTeamRank = Array.IndexOf(TeamRankCodes.All, rank) + 1,
        });
    }
}
