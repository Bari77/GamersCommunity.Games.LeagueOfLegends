using Xunit;
using GamersCommunity.Core.Stats;
using LeagueOfLegends.Consumer.Services.Infra;
using LeagueOfLegends.Database.Context;
using LeagueOfLegends.Database.Models;
using Microsoft.EntityFrameworkCore;

namespace LeagueOfLegends.Tests.Services.Infra;

public class GameStatsProviderTests
{
    private static readonly DateTime Now = new(2026, 12, 14, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Recent = Now.AddDays(-3);
    private static readonly DateTime Old = Now.AddDays(-90);

    [Fact]
    public async Task Counts_profiles_and_teams_with_their_recent_share()
    {
        await using var context = CreateContext();
        context.Players.AddRange(Player(1, Old), Player(2, Recent));
        context.Teams.AddRange(Team(1, created: Old, modified: Old), Team(2, created: Recent, modified: Recent));
        await context.SaveChangesAsync();

        var stats = (await new GameStatsProvider(context).CollectAsync(Now)).ToDictionary(s => s.Key);

        Assert.Equal(2, stats["players"].Value);
        Assert.Equal(1, stats["players"].Last30Days);
        Assert.Equal(2, stats["teams"].Value);
        Assert.Equal(1, stats["teams"].Last30Days);
        Assert.Equal(1, stats["teams.active"].Value);
    }

    [Fact]
    public async Task Rates_team_ads_by_the_applications_received_while_they_were_up()
    {
        await using var context = CreateContext();
        context.TeamApplicationStatuses.AddRange(
            new TeamApplicationStatus { Id = 1, Code = TeamApplicationStatusCodes.Pending },
            new TeamApplicationStatus { Id = 2, Code = TeamApplicationStatusCodes.Accepted });
        context.Teams.AddRange(Team(1, Old, Old), Team(2, Old, Old));
        context.LfgAds.AddRange(
            Ad(1, LfgAdKinds.Team, team: 1, created: Now.AddDays(-5)),
            Ad(2, LfgAdKinds.Team, team: 2, created: Now.AddDays(-5)),
            Ad(3, LfgAdKinds.Player, team: null, created: Now.AddDays(-1)));
        context.TeamApplications.AddRange(
            new TeamApplication { Id = 1, IdTeam = 1, IdPlayer = 1, IdStatus = 2, CreationDate = Now.AddDays(-4), ReviewedAt = Now.AddDays(-2) },
            new TeamApplication { Id = 2, IdTeam = 2, IdPlayer = 1, IdStatus = 1, CreationDate = Now.AddDays(-10) });
        await context.SaveChangesAsync();

        var stats = (await new GameStatsProvider(context).CollectAsync(Now)).ToDictionary(s => s.Key);

        Assert.Equal(50, stats["recruit.answered"].Value);
        Assert.Equal(GameStatUnit.Percent, stats["recruit.answered"].Unit);
        Assert.Equal(1, stats["applications.accepted"].Value);
        Assert.Equal(2, stats["teams.active"].Value);
    }

    [Fact]
    public async Task Reports_zero_rather_than_dividing_by_zero_on_an_empty_game()
    {
        await using var context = CreateContext();

        Assert.All(await new GameStatsProvider(context).CollectAsync(Now), s => Assert.Equal(0, s.Value));
    }

    private static LeagueOfLegendsDbContext CreateContext() => new(
        new DbContextOptionsBuilder<LeagueOfLegendsDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static Player Player(int id, DateTime created) => new() { Id = id, IdUser = id, CreationDate = created, ModificationDate = created };

    private static Team Team(int id, DateTime created, DateTime modified) => new()
    {
        Id = id, Entitled = $"T{id}", Discriminator = "0001", CreationDate = created, ModificationDate = modified,
    };

    private static LfgAd Ad(int id, string kind, int? team, DateTime created) => new()
    {
        Id = id, Kind = kind, IdTeam = team, IdPlayer = 1, Body = "b", CreationDate = created, ModificationDate = created,
        ExpiresAt = created.AddDays(2), IsActive = true,
    };
}
