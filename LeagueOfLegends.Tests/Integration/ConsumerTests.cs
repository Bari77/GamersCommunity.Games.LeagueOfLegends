using GamersCommunity.Core.Enums;
using GamersCommunity.Core.Stats;
using GamersCommunity.Core.Tests;
using LeagueOfLegends.Database.Context;
using Xunit;

namespace LeagueOfLegends.Tests.Integration;

[Collection(ConsumerCollection.Name)]
public class ConsumerTests(ConsumerFixture consumer) : ConsumerTests<LeagueOfLegendsDbContext>(consumer)
{
    [IntegrationFact]
    public async Task Dashboard_figures_answer()
    {
        var stats = await consumer.SendAsync(GameStatsBus.Resource, GameStatsBus.Action, type: BusServiceTypeEnum.INFRA);

        Assert.Contains(stats.EnumerateArray(), s => s.GetProperty("key").GetString() == "players");
    }
}
