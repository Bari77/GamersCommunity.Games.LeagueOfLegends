using GamersCommunity.Core.Games;

namespace LeagueOfLegends.Tests.Integration;

/// <summary>
/// <c>game.json</c>: what the game announces to the platform, hence what the Gateway and the fronts may call.
/// </summary>
internal static class GameManifestFile
{
    public static GameManifest Load() =>
        GameRegistrationExtensions.LoadManifest(Path.Combine(AppContext.BaseDirectory, "game.json"), "http://localhost");
}
