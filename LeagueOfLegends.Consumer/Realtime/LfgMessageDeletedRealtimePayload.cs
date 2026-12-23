namespace LeagueOfLegends.Consumer.Realtime;

public sealed class LfgMessageDeletedRealtimePayload
{
    public Guid PublicId { get; init; }
    public string Kind { get; init; } = "";

    /// <summary>
    /// Withdrawn by its author: the readers drop it instead of showing that a moderator deleted it.
    /// </summary>
    public bool ByAuthor { get; init; }
}
