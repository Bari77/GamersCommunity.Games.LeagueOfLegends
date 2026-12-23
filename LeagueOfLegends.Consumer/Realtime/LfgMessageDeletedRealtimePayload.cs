namespace LeagueOfLegends.Consumer.Realtime;

public sealed class LfgMessageDeletedRealtimePayload
{
    public Guid PublicId { get; init; }
    public string Kind { get; init; } = "";
}
