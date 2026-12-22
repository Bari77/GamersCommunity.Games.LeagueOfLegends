using GamersCommunity.Core.Rabbit;

namespace LeagueOfLegends.Consumer.Integration;

public interface IPlatformIdentityClient
{
    /// <summary>
    /// Platform public id of the authenticated caller, or null when Platform has no such account or does not answer.
    /// </summary>
    Task<Guid?> FindUserPublicIdAsync(BusMessage message, CancellationToken ct);
}
