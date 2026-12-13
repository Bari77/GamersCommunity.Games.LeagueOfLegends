using GamersCommunity.Core.Rabbit;
using LeagueOfLegends.Consumer;
using LeagueOfLegends.Consumer.Integration;
using Microsoft.Extensions.Options;
using Serilog.Core;
using Xunit;

namespace LeagueOfLegends.Tests.Integration;

/// <summary>
/// The platform only knows what <c>game.json</c> says: it must match the code it describes.
/// </summary>
public class GameManifestTests
{
    [Fact]
    public void Announces_the_identity_the_microservice_uses()
    {
        var game = GameManifestFile.Load();

        Assert.Equal(PlatformEventsSubscriber.MicroserviceId, game.Id);
        var broker = new RabbitMQSettings { Hostname = "", Username = "", Password = "", Timeout = 1 };
        var consumer = new LeagueOfLegendsServiceConsumer(Options.Create(broker), null!, Logger.None);
        Assert.Equal(consumer.QUEUE, game.Queue);
    }

    [Fact]
    public void Announces_what_the_front_really_exposes()
    {
        var front = GameManifestFile.Load().Front;
        var root = FrontDirectory();
        var federation = File.ReadAllText(Path.Combine(root, "federation.config.mjs"));
        var routes = File.ReadAllText(Path.Combine(root, "src", "app", "league-of-legends.routes.ts"));

        Assert.Contains($"name: \"{front.Remote}\"", federation, StringComparison.Ordinal);
        Assert.Contains($"\"{front.Module}\": \"./src/app/league-of-legends.routes.ts\"", federation, StringComparison.Ordinal);
        Assert.Contains($"export const {front.Export}: Routes", routes, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(root, "public", front.Logo)), $"public/{front.Logo} is missing.");
    }

    private static string FrontDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "LeagueOfLegends.Front")))
            directory = directory.Parent;

        return Path.Combine(directory?.FullName ?? throw new DirectoryNotFoundException("LeagueOfLegends.Front"), "LeagueOfLegends.Front");
    }
}
