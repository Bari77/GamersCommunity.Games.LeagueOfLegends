using GamersCommunity.Core.Rabbit;
using GamersCommunity.Core.Tests;
using LeagueOfLegends.Consumer;
using LeagueOfLegends.Consumer.Integration;
using LeagueOfLegends.Consumer.Realtime;
using Microsoft.Extensions.Options;
using Serilog.Core;
using Xunit;

namespace LeagueOfLegends.Tests.Integration;

public class GameManifestTests() : GamersCommunity.Core.Tests.GameManifestTests("LeagueOfLegends.Front", "src/app/league-of-legends.routes.ts")
{
    protected override string MicroserviceId => PlatformEventsSubscriber.MicroserviceId;

    protected override string Queue => new LeagueOfLegendsServiceConsumer(
        Options.Create(new RabbitMQSettings { Hostname = "", Username = "", Password = "", Timeout = 1 }),
        null!,
        Logger.None).QUEUE;

    [Fact]
    public void Names_itself_the_same_way_in_its_realtime_feed()
    {
        var id = GameManifestFile.Load().Id;
        var environments = Path.Combine(FrontDirectory(), "src", "environments");

        Assert.Equal(RealtimeGames.LeagueOfLegends, id);
        Assert.All(Directory.GetFiles(environments, "*.ts"), file =>
            Assert.Contains($"/hubs/lfg?game={id}\"", File.ReadAllText(file), StringComparison.Ordinal));
    }
}
