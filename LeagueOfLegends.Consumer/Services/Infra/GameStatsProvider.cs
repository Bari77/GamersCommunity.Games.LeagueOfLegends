using GamersCommunity.Core.Stats;
using Microsoft.EntityFrameworkCore;
using LeagueOfLegends.Database.Context;
using LeagueOfLegends.Database.Models;

namespace LeagueOfLegends.Consumer.Services.Infra;

/// <summary>
/// Figures of League of Legends for the Platform's administration dashboard (Core <c>docs/GAME_STATS.md</c>).
/// </summary>
public sealed class GameStatsProvider(LeagueOfLegendsDbContext context) : IGameStatsProvider
{
    private static readonly TimeSpan Window = TimeSpan.FromDays(30);

    public async Task<IReadOnlyList<GameStat>> CollectAsync(DateTime now, CancellationToken ct = default)
    {
        var since = now - Window;

        var players = context.Players.AsNoTracking();
        var teams = context.Teams.AsNoTracking();
        var ads = context.LfgAds.AsNoTracking();
        var applications = context.TeamApplications.AsNoTracking();

        // A team is active when something happened in it over the window: a change of its page, a new member,
        // an application, an ad or a wall post.
        var activeTeams = await teams.CountAsync(
            t => t.ModificationDate >= since
                 || t.TeamMembers.Any(m => m.CreationDate >= since)
                 || t.TeamApplications.Any(a => a.CreationDate >= since)
                 || t.LfgAds.Any(a => a.CreationDate >= since)
                 || t.GamePosts.Any(p => p.CreationDate >= since),
            ct);

        // A recruitment ad is answered when its team received an application while the ad was up.
        var recruitAds = ads.Where(a => a.Kind == LfgAdKinds.Team && a.IdTeam != null && a.CreationDate >= since);
        var recruitAdCount = await recruitAds.CountAsync(ct);
        var answeredRecruitAds = await recruitAds.CountAsync(
            a => applications.Any(app => app.IdTeam == a.IdTeam
                                         && app.CreationDate >= a.CreationDate
                                         && app.CreationDate <= a.ExpiresAt),
            ct);

        var accepted = applications.Where(a => a.IdStatusNavigation.Code == TeamApplicationStatusCodes.Accepted);

        return
        [
            Count("players", "Profiles", "Fiches", await players.CountAsync(ct), await players.CountAsync(p => p.CreationDate >= since, ct)),
            Count("teams", "Teams", "Teams", await teams.CountAsync(ct), await teams.CountAsync(t => t.CreationDate >= since, ct)),
            Count("teams.active", "Active teams (30 days)", "Teams actives (30 jours)", activeTeams),
            Count("lfg.active", "Ads online", "Annonces en ligne", await ads.CountAsync(a => a.IsActive && a.ExpiresAt > now, ct), await ads.CountAsync(a => a.CreationDate >= since, ct)),
            Percent("recruit.answered", "Team ads with an application (30 days)", "Annonces de team ayant reçu une candidature (30 jours)", answeredRecruitAds, recruitAdCount),
            Count("applications.accepted", "Accepted applications", "Candidatures acceptées", await accepted.CountAsync(ct), await accepted.CountAsync(a => a.ReviewedAt >= since, ct)),
        ];
    }

    private static GameStat Count(string key, string en, string fr, int value, int? last30Days = null) => new()
    {
        Key = key,
        Label = new Dictionary<string, string> { ["en"] = en, ["fr"] = fr },
        Value = value,
        Last30Days = last30Days,
    };

    private static GameStat Percent(string key, string en, string fr, int part, int total) => new()
    {
        Key = key,
        Label = new Dictionary<string, string> { ["en"] = en, ["fr"] = fr },
        Value = total == 0 ? 0 : Math.Round(100.0 * part / total, 1),
        Unit = GameStatUnit.Percent,
    };
}
