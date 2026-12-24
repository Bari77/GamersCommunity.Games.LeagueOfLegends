namespace LeagueOfLegends.Consumer.Models;

public sealed class LfgAdReportRequest
{
    public Guid PublicId { get; init; }

    /// <summary>
    /// Rule the reporter chose, one of <c>ConductRules</c>.
    /// </summary>
    public string? Rule { get; init; }

    public string? Details { get; init; }
}
