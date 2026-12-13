using System.Text.Json;

namespace LeagueOfLegends.Tests.Integration;

/// <summary>
/// <c>contracts/federation.contract.json</c>: what the Gateway and the fronts may call.
/// </summary>
internal sealed record FederationContract(IReadOnlyList<FederationContract.ContractResource> Resources)
{
    public static FederationContract Load()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(PathIn(directory)))
            directory = directory.Parent;

        var json = File.ReadAllText(PathIn(directory ?? throw new FileNotFoundException("federation.contract.json")));
        return JsonSerializer.Deserialize<FederationContract>(json, JsonSerializerOptions.Web)!;
    }

    private static string PathIn(DirectoryInfo directory) =>
        Path.Combine(directory.FullName, "contracts", "federation.contract.json");

    internal sealed record ContractResource(string Type, string Name, IReadOnlyList<string> Actions);
}
