using GamersCommunity.Core.Enums;
using GamersCommunity.Core.Services;
using LeagueOfLegends.Database.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LeagueOfLegends.Tests.Integration;

/// <summary>
/// The real host is built but not started, so these run everywhere.
/// </summary>
[Collection(ConsumerCollection.Name)]
public class ConsumerCompositionTests
{
    [Fact]
    public async Task Manifest_and_registered_services_match()
    {
        using var host = await ConsumerProcess.BuildHostAsync();
        using var scope = host.Services.CreateScope();
        var services = scope.ServiceProvider.GetServices<IBusService>()
            .Select(s => (s.Type.ToString(), s.Resource)).ToList();
        var manifest = GameManifestFile.Load().Resources.Select(r => (r.Type.ToString(), r.Name)).ToList();

        Assert.Equal(services.Distinct(), services);
        Assert.Empty(manifest.Except(services));
        Assert.Empty(services.Where(s => s.Item1 == nameof(BusServiceTypeEnum.DATA)).Except(manifest));
    }

    [Fact]
    public async Task Model_has_no_change_without_a_migration()
    {
        using var host = await ConsumerProcess.BuildHostAsync();
        using var scope = host.Services.CreateScope();

        Assert.False(scope.ServiceProvider.GetRequiredService<LeagueOfLegendsDbContext>().Database.HasPendingModelChanges());
    }
}
