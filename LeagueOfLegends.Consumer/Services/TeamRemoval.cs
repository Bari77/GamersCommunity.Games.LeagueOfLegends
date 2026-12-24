using LeagueOfLegends.Database.Context;
using LeagueOfLegends.Database.Models;
using Microsoft.EntityFrameworkCore;

namespace LeagueOfLegends.Consumer.Services;

/// <summary>
/// End of a team, whether its captain disbands it or deletes their account.
/// </summary>
internal static class TeamRemoval
{
    /// <summary>
    /// Removes the team and everything it owns, in the caller's unit of work: nothing is saved here.
    /// </summary>
    public static async Task StageAsync(LeagueOfLegendsDbContext context, Team team, CancellationToken ct)
    {
        context.TeamApplications.RemoveRange(await context.TeamApplications.Where(a => a.IdTeam == team.Id).ToListAsync(ct));
        context.GamePosts.RemoveRange(await context.GamePosts.Where(p => p.IdTeam == team.Id).ToListAsync(ct));
        context.LfgAds.RemoveRange(await context.LfgAds.Where(a => a.IdTeam == team.Id).ToListAsync(ct));
        context.TeamLinks.RemoveRange(await context.TeamLinks.Where(l => l.IdTeam == team.Id).ToListAsync(ct));
        context.TeamMembers.RemoveRange(await context.TeamMembers.Where(m => m.IdTeam == team.Id).ToListAsync(ct));
        context.Teams.Remove(team);
    }
}
