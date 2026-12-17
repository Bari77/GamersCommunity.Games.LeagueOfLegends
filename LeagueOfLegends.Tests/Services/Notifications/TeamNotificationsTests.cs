using GamersCommunity.Core.Notifications;
using LeagueOfLegends.Consumer.Integration;
using LeagueOfLegends.Consumer.Models;
using LeagueOfLegends.Database.Context;
using LeagueOfLegends.Database.Models;
using LeagueOfLegends.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace LeagueOfLegends.Tests.Services.Notifications;

public sealed class TeamNotificationsTests : IGameNotifier, IDisposable
{
    private static readonly Guid Captain = Guid.NewGuid();
    private static readonly Guid Coach = Guid.NewGuid();
    private static readonly Guid Teammate = Guid.NewGuid();
    private static readonly Guid Applicant = Guid.NewGuid();

    private readonly LeagueOfLegendsDbContext _context = new(
        new DbContextOptionsBuilder<LeagueOfLegendsDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private readonly List<GameNotification> _sent = [];

    private readonly TeamApplicationDto _application = new()
    {
        TeamPublicId = Guid.NewGuid(),
        TeamName = "Karmine",
        Nickname = "Faker",
        PlatformUserPublicId = Applicant,
    };

    public TeamNotificationsTests()
    {
        _context.TeamRanks.AddRange(TeamRankCodes.All.Select((code, i) => new TeamRank { Id = i + 1, Code = code }));
        _context.Teams.Add(new Team { Id = 1, Entitled = "Karmine", Discriminator = "0001", IdCaptain = 1 });
        AddMember(1, Captain, TeamRankCodes.Captain);
        AddMember(2, Coach, TeamRankCodes.Coach);
        AddMember(3, Teammate, TeamRankCodes.Player);
        _context.SaveChanges();
    }

    public void Dispose() => _context.Dispose();

    Task IGameNotifier.NotifyAsync(GameNotification notification, CancellationToken ct)
    {
        _sent.Add(notification);
        return Task.CompletedTask;
    }

    [Fact]
    public async Task Tells_who_can_review_the_application()
    {
        await new TeamNotifications(_context, this).OnApplicationCreatedAsync(_application, 1, default);

        var sent = Assert.Single(_sent);
        Assert.Equal(TeamNotifications.ApplicationReceived, sent.Kind);
        Assert.Equal(new HashSet<Guid> { Captain, Coach }, sent.Recipients.ToHashSet());
        Assert.Equal($"/teams/{_application.TeamPublicId}", sent.Path);
        Assert.Empty(GameNotificationValidator.Validate(sent, GameManifestFile.Load()));
    }

    [Theory]
    [InlineData(true, "Welcome")]
    [InlineData(false, "declined")]
    public async Task Tells_the_applicant_the_answer(bool accepted, string expected)
    {
        await new TeamNotifications(_context, this).OnApplicationReviewedAsync(_application, accepted, default);

        var sent = Assert.Single(_sent);
        Assert.Equal([Applicant], sent.Recipients);
        Assert.Contains(expected, sent.Title["en"], StringComparison.Ordinal);
        Assert.Empty(GameNotificationValidator.Validate(sent, GameManifestFile.Load()));
    }

    private void AddMember(int id, Guid platformUser, string rank)
    {
        _context.Players.Add(new Player { Id = id, PlatformUserPublicId = platformUser });
        _context.TeamMembers.Add(new TeamMember
        {
            Id = id,
            IdTeam = 1,
            IdPlayer = id,
            IdTeamRank = Array.IndexOf(TeamRankCodes.All, rank) + 1,
        });
    }
}
