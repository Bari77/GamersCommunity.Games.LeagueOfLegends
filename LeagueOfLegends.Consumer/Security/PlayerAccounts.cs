using GamersCommunity.Core.Rabbit;
using LeagueOfLegends.Consumer.Integration;
using LeagueOfLegends.Database.Context;
using LeagueOfLegends.Database.Models;
using Microsoft.EntityFrameworkCore;

namespace LeagueOfLegends.Consumer.Security;

/// <summary>
/// Opens the LoL sheet of the caller and keeps it linked to the Platform account Platform vouches for.
/// </summary>
public static class PlayerAccounts
{
    /// <remarks>
    /// When Platform cannot vouch for the caller, the sheet is still served: an existing link is left as is and a
    /// new sheet stays unlinked until the next load.
    /// </remarks>
    public static async Task<Player> GetOrCreateAsync(
        LeagueOfLegendsDbContext context,
        IPlatformIdentityClient identities,
        BusMessage message,
        CancellationToken ct)
    {
        var idKeycloak = CallerAuth.RequireKeycloakId(message);
        var verified = await identities.FindUserPublicIdAsync(message, ct);
        var player = await context.Players.FirstOrDefaultAsync(p => p.IdKeycloak == idKeycloak, ct);

        if (player is not null && (verified is null || player.PlatformUserPublicId == verified))
            return player;

        var now = DateTime.UtcNow;

        // Sheets created before identities were verified may hold somebody else's account: it goes back to its owner.
        if (verified is not null)
        {
            var usurper = await context.Players
                .FirstOrDefaultAsync(p => p.PlatformUserPublicId == verified && p.IdKeycloak != idKeycloak, ct);
            if (usurper is not null)
            {
                usurper.PlatformUserPublicId = null;
                usurper.ModificationDate = now;
            }
        }

        if (player is null)
        {
            player = new Player { PublicId = Guid.NewGuid(), IdKeycloak = idKeycloak, CreationDate = now };
            context.Players.Add(player);
        }

        player.PlatformUserPublicId = verified;
        player.ModificationDate = now;
        await context.SaveChangesAsync(ct);

        return player;
    }
}
