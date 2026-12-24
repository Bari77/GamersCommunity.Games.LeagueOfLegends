using GamersCommunity.Core.Enums;
using GamersCommunity.Core.Events;
using GamersCommunity.Core.Exceptions;
using GamersCommunity.Core.Moderation;
using GamersCommunity.Core.Outbox;
using GamersCommunity.Core.Platform;
using GamersCommunity.Core.Rabbit;
using GamersCommunity.Core.Realtime;
using GamersCommunity.Core.Serialization;
using GamersCommunity.Core.Services;
using LeagueOfLegends.Consumer.Models;
using LeagueOfLegends.Consumer.Realtime;
using LeagueOfLegends.Consumer.Services.Data;
using LeagueOfLegends.Database.Context;
using LeagueOfLegends.Database.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Serilog.Core;
using Xunit;

namespace LeagueOfLegends.Tests.Services.Data;

/// <summary>
/// Who may take a message off the team walls and the public chats.
/// </summary>
public sealed class MessageModerationTests : IPlatformModeratorsClient, IPlatformReportsClient, IPlatformSanctionsClient, IRealtimeEventPublisher, IOutbox, IDisposable
{
    private const int Author = 1;
    private const int Staff = 2;
    private const int Member = 3;
    private const int Stranger = 4;

    private static readonly Guid Moderator = Guid.NewGuid();
    private static readonly Guid Post = Guid.NewGuid();
    private static readonly Guid Ad = Guid.NewGuid();
    private static readonly Guid AuthorAccount = Guid.NewGuid();

    private readonly LeagueOfLegendsDbContext _context = new(
        new DbContextOptionsBuilder<LeagueOfLegendsDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private readonly List<object> _published = [];
    private readonly List<GameContentRemovedEvent> _notices = [];
    private string? _askedGame;
    private ReportedContent? _report;

    public MessageModerationTests()
    {
        _context.TeamRanks.AddRange(TeamRankCodes.All.Select((code, i) => new TeamRank { Id = i + 1, Code = code }));
        _context.Teams.Add(new Team { Id = 1, Entitled = "Karmine", Discriminator = "0001", IdCaptain = 2 });
        AddMember(Author, TeamRankCodes.Player);
        AddMember(Staff, TeamRankCodes.Coach);
        AddMember(Member, TeamRankCodes.Player);
        _context.Players.Add(new Player { Id = Stranger, IdKeycloak = KeycloakOf(Stranger), PlatformUserPublicId = Guid.NewGuid() });
        _context.GamePosts.Add(new GamePost { Id = 1, PublicId = Post, IdPlayer = Author, IdTeam = 1, Body = "<p>insult</p>" });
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

    Task IPlatformReportsClient.ReportMessageAsync(
        BusMessage message, Guid authorPlatformUserPublicId, string source, string body, string? linkUrl, CancellationToken ct) =>
        throw new NotSupportedException();

    Task IPlatformReportsClient.ReportContentAsync(BusMessage message, ReportedContent content, CancellationToken ct)
    {
        _report = content;
        return Task.CompletedTask;
    }

    void IOutbox.Add(string exchange, IntegrationEvent integrationEvent)
    {
        Assert.Equal(IntegrationExchanges.GameNotifications, exchange);
        _notices.Add(Assert.IsType<GameContentRemovedEvent>(integrationEvent));
    }

    void IOutbox.Add(string queue, BusMessage request) => throw new NotSupportedException();

    Task IOutbox.SaveAsync(CancellationToken ct) => throw new NotSupportedException();

    Task IPlatformSanctionsClient.EnsureCanPublishAsync(BusMessage message, CancellationToken ct) => Task.CompletedTask;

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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_author_of_a_removed_post_learns_which_rule_and_why(bool byStaff)
    {
        await DeletePostAsync(byStaff ? KeycloakOf(Staff) : Moderator);

        AssertNotice("insult");
    }

    [Fact]
    public async Task Nothing_is_removed_without_a_rule_and_an_explanation()
    {
        Assert.Equal("RULE_MANDATORY", (await RefusedAsync(PostService(), Post, new { publicId = Post, explanation = "Insult" })).Code);
        Assert.Equal("REASON_MANDATORY", (await RefusedAsync(PostService(), Post, new { publicId = Post, rule = ConductRules.Harassment })).Code);
        Assert.Equal("RULE_MANDATORY", (await RefusedAsync(Ads(), Ad, new { publicId = Ad, rule = "ugly", explanation = "Insult" })).Code);

        Assert.Single(_context.GamePosts);
        Assert.True(Assert.Single(_context.LfgAds).IsActive);
        Assert.Empty(_notices);

        static Task<BadRequestException> RefusedAsync(IBusService service, Guid publicId, object data) =>
            Assert.ThrowsAsync<BadRequestException>(() => SendAsync(service, publicId, Moderator, data: data));
    }

    [Fact]
    public async Task Authors_delete_their_own_content_without_a_notice()
    {
        await SendAsync(PostService(), Post, KeycloakOf(Author), data: new { publicId = Post });
        await SendAsync(Ads(), Ad, KeycloakOf(Author), data: new { publicId = Ad });

        Assert.Empty(_notices);
    }

    [Fact]
    public async Task A_moderator_takes_a_chat_message_off_for_everyone()
    {
        await DeleteAdAsync(Moderator);

        // Kept, so that deleting it does not reset its author's cooldown.
        Assert.False(Assert.Single(_context.LfgAds).IsActive);
        var deleted = Assert.IsType<LfgMessageDeletedRealtimeEvent>(Assert.Single(_published));
        Assert.Equal((Ad, LfgAdKinds.Player), (deleted.Message.PublicId, deleted.Message.Kind));
        AssertNotice("insult");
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

    [Fact]
    public async Task The_chat_shows_that_a_message_was_deleted_without_its_text_or_author()
    {
        await DeleteAdAsync(Moderator);

        var shown = Assert.Single(await ListAsync());

        Assert.True(shown.IsDeleted);
        Assert.Equal(Ad, shown.PublicId);
        Assert.Equal(("", "", Guid.Empty, Guid.Empty), (shown.Body, shown.SenderNickname, shown.PlayerPublicId, shown.PlatformUserPublicId));
    }

    [Fact]
    public async Task An_author_withdraws_a_chat_message_without_a_trace_nor_a_new_turn()
    {
        await DeleteAdAsync(KeycloakOf(Author));

        Assert.Null(_askedGame);
        Assert.Empty(await ListAsync());
        Assert.False(Assert.Single(_context.LfgAds).IsActive);
        Assert.True(Assert.IsType<LfgMessageDeletedRealtimeEvent>(Assert.Single(_published)).Message.ByAuthor);
    }

    [Fact]
    public async Task A_report_quotes_the_stored_message_and_names_its_author()
    {
        await SendAsync(Ads(), Ad, KeycloakOf(Stranger), "Report", new { publicId = Ad, rule = ConductRules.Hate, details = "Again" });

        Assert.Equal(
            new ReportedContent
            {
                AuthorPlatformUserPublicId = AuthorAccount,
                Source = "League of Legends chat",
                Body = "insult",
                LinkUrl = "/league-of-legends",
                Rule = ConductRules.Hate,
                Details = "Again",
            },
            _report);
        await DeleteAdAsync(Moderator);
        await Assert.ThrowsAsync<NotFoundException>(() => SendAsync(Ads(), Ad, KeycloakOf(Stranger), "Report"));
    }

    [Fact]
    public async Task A_message_breaking_the_rules_is_neither_stored_nor_published()
    {
        await RefusedAsync("quelle salope", "MESSAGE_BLOCKED_WORD");
        await RefusedAsync("https://evil.example", "MESSAGE_LINK");

        await PostAsync("LF guild");
        _context.LfgAds.Single(a => a.Body == "LF guild").CreationDate = DateTime.UtcNow.AddMinutes(-10);
        await _context.SaveChangesAsync();
        _published.Clear();

        await RefusedAsync("lf GUILD !", "MESSAGE_REPEATED");
        await PostAsync("LF raid");

        async Task RefusedAsync(string body, string code)
        {
            Assert.Equal(code, (await Assert.ThrowsAsync<BadRequestException>(() => PostAsync(body))).Code);
            Assert.DoesNotContain(_context.LfgAds, a => a.Body == body);
            Assert.Empty(_published);
        }
    }

    private static Guid KeycloakOf(int player) => new(player, 0, 0, new byte[8]);

    private Task DeletePostAsync(Guid caller) => SendAsync(PostService(), Post, caller);

    private GamePostsService PostService() => new(_context, null!, this, this, Logger.None);

    private Task DeleteAdAsync(Guid caller) => SendAsync(Ads(), Ad, caller);

    private LfgAdsService Ads() => new(
        _context, this, this, this, this, new MessageRules(Options.Create(new MessageRulesOptions())), this, Logger.None);

    private Task PostAsync(string body) => Ads().HandleAsync(new BusMessage
    {
        Type = BusServiceTypeEnum.DATA,
        Resource = "LfgAds",
        Action = "Create",
        Data = JsonSafe.Serialize(new { body }),
        Caller = new CallerIdentity { Subject = KeycloakOf(Stranger).ToString() },
    });

    private async Task<List<LfgAdSummaryDto>> ListAsync() => JsonSafe.Deserialize<List<LfgAdSummaryDto>>(
        await Ads().HandleAsync(new BusMessage { Type = BusServiceTypeEnum.DATA, Resource = "LfgAds", Action = "ListRecent" }))!;

    private static Task<string> SendAsync(IBusService service, Guid publicId, Guid caller, string action = "Delete", object? data = null) => service.HandleAsync(new BusMessage
    {
        Type = BusServiceTypeEnum.DATA,
        Resource = service.Resource,
        Action = action,
        Data = JsonSafe.Serialize(data ?? new { publicId, rule = ConductRules.Harassment, explanation = "Insults a player" }),
        Caller = new CallerIdentity { Subject = caller.ToString() },
    });

    private void AssertNotice(string excerpt)
    {
        var notice = Assert.Single(_notices);
        Assert.Equal(
            ("league-of-legends", AuthorAccount, excerpt, ConductRules.Harassment, "Insults a player"),
            (notice.Game, notice.AuthorPlatformUserPublicId, notice.Excerpt, notice.Rule, notice.Explanation));
    }

    private void AddMember(int id, string rank)
    {
        _context.Players.Add(new Player { Id = id, IdKeycloak = KeycloakOf(id), PlatformUserPublicId = id == Author ? AuthorAccount : Guid.NewGuid() });
        _context.TeamMembers.Add(new TeamMember
        {
            Id = id,
            IdTeam = 1,
            IdPlayer = id,
            IdTeamRank = Array.IndexOf(TeamRankCodes.All, rank) + 1,
        });
    }
}
