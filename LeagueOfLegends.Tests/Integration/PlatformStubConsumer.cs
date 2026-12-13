using GamersCommunity.Core.Rabbit;
using Microsoft.Extensions.Options;
using Serilog.Core;

namespace LeagueOfLegends.Tests.Integration;

internal sealed class PlatformStubConsumer(IOptions<RabbitMQSettings> options, BusRouter router)
    : BasicServiceConsumer(options, router, Logger.None);
