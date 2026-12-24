using GamersCommunity.Core.AccountData;
using GamersCommunity.Core.Games;
using GamersCommunity.Core.Hosting;
using GamersCommunity.Core.Logging;
using GamersCommunity.Core.Moderation;
using GamersCommunity.Core.Outbox;
using GamersCommunity.Core.Platform;
using GamersCommunity.Core.Services;
using GamersCommunity.Core.Stats;
using LeagueOfLegends.Consumer.Configuration;
using LeagueOfLegends.Consumer.Integration;
using LeagueOfLegends.Consumer.Services.Infra;
using LeagueOfLegends.Database.Context;
using LeagueOfLegends.Database.Seed;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog;

namespace LeagueOfLegends.Consumer;

public class Program
{
    public static Task Main(string[] args) =>
        GamersCommunityConsumerHost.RunAsync<LeagueOfLegendsDbContext, LeagueOfLegendsServiceConsumer>(
            args,
            consoleTitle: "LeagueOfLegends MicroService",
            configureLogging: (context, logging) =>
            {
                var loggerSettings = context.Configuration.GetSection("LoggerSettings").Get<LoggerSettings>() ?? new LoggerSettings();
                Logger.Initialize(loggerSettings, "LeagueOfLegends MS", context.HostingEnvironment, context.Configuration);
                logging.ClearProviders();
                Log.Information("Starting ...");
            },
            configureServices: (context, services) =>
            {
                services.AddOptions<AppSettings>().Bind(context.Configuration.GetSection("AppSettings")).ValidateOnStart();
                services.AddRealtimeEventPublisher();
                services.AddPlatformRpcClients();
                services.AddMessageRules(
                    context.Configuration,
                    "leagueoflegends.com", "riotgames.com", "op.gg", "u.gg", "dpm.lol", "leagueofgraphs.com");
                services.AddScoped<ITeamWhispers, TeamWhispers>();
                services.AddScoped<ITeamNotifications, TeamNotifications>();
                services.Scan(scan => scan
                    .FromAssembliesOf(typeof(AppSettings))
                    .AddClasses(c => c.AssignableTo<IBusService>())
                    .AsImplementedInterfaces()
                    .WithScopedLifetime());
                services.AddScoped<HealthService>();
                services.AddGameStats<GameStatsProvider>();
                services.AddAccountData<AccountDataProvider>();
                services.AddHostedService<PlatformEventsSubscriber>();
                services.AddGameRegistration(context.Configuration);
                services.AddOutbox<LeagueOfLegendsDbContext>();
            },
            afterMigrate: async (db, sp, _) =>
            {
                var seedLogger = sp.GetRequiredService<ILoggerFactory>().CreateLogger("ReferenceDataSeed");
                await ReferenceDataSeed.EnsureAsync(db, seedLogger);
            });
}
