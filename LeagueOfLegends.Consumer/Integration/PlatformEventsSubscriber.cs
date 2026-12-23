using GamersCommunity.Core.Platform;
using GamersCommunity.Core.Rabbit;
using LeagueOfLegends.Database.Context;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Serilog;

namespace LeagueOfLegends.Consumer.Integration;

/// <summary>
/// Keeps the names and avatars of the Platform users up to date in the game's database.
/// </summary>
public sealed class PlatformEventsSubscriber(IOptions<RabbitMQSettings> opts, IServiceScopeFactory scopeFactory, ILogger logger)
    : PlatformUserSnapshotSubscriber<LeagueOfLegendsDbContext>(MicroserviceId, opts, scopeFactory, logger)
{
    public const string MicroserviceId = "leagueoflegends";
}
