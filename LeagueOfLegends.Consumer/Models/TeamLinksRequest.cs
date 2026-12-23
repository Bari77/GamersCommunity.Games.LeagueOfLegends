namespace LeagueOfLegends.Consumer.Models;

/// <summary>
/// The team whose links are read, added or reordered.
/// </summary>
public sealed class TeamLinksRequest
{
    public Guid TeamPublicId { get; init; }
}
