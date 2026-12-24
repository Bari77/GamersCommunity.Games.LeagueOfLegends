namespace LeagueOfLegends.Consumer.Models;

public sealed class LfgAdDeleteRequest
{
    public Guid PublicId { get; init; }

    /// <summary>
    /// Broken rule, one of <c>ConductRules</c>. Asked, like <see cref="Explanation"/>, from anyone but the author.
    /// </summary>
    public string? Rule { get; init; }

    /// <summary>
    /// Read by the author of the message.
    /// </summary>
    public string? Explanation { get; init; }
}
