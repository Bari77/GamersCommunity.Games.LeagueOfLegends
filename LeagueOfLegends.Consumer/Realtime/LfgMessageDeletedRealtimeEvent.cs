namespace LeagueOfLegends.Consumer.Realtime;

public sealed class LfgMessageDeletedRealtimeEvent
{
    public string Type { get; init; } = RealtimeEventTypes.LfgMessageDeleted;

    public string Game { get; init; } = RealtimeGames.LeagueOfLegends;

    public required LfgMessageDeletedRealtimePayload Message { get; init; }
}
