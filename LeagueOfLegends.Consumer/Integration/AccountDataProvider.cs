using GamersCommunity.Core.AccountData;
using LeagueOfLegends.Consumer.Security;
using LeagueOfLegends.Consumer.Services;
using LeagueOfLegends.Database.Context;
using LeagueOfLegends.Database.Models;
using Microsoft.EntityFrameworkCore;

namespace LeagueOfLegends.Consumer.Integration;

/// <summary>
/// Everything the game holds about a player: what they download, and what goes with their account. A new table that
/// holds something about a player goes in both.
/// </summary>
public sealed class AccountDataProvider(
    LeagueOfLegendsDbContext context,
    ITeamWhispers whispers,
    ITeamNotifications notifications) : IAccountDataProvider
{
    public async Task<object?> ExportAsync(Guid accountId, CancellationToken ct = default)
    {
        var id = await FindPlayerIdAsync(accountId, ct);
        if (id == 0)
            return null;

        return new
        {
            Profile = await context.Players.AsNoTracking().Where(p => p.Id == id).Select(p => new
            {
                p.PublicId,
                p.CreationDate,
                p.PresentationIrl,
                p.PresentationIg,
                p.LayoutJson,
                p.GameName,
                p.TagLine,
                Region = p.IdRegionNavigation != null ? p.IdRegionNavigation.Code : null,
                PrimaryLane = p.IdPrimaryLaneNavigation != null ? p.IdPrimaryLaneNavigation.Code : null,
                p.SoloTier,
                p.SoloDivision,
                p.SoloLp,
                p.FlexTier,
                p.FlexDivision,
                p.FlexLp,
            }).FirstAsync(ct),
            SecondaryLanes = await context.PlayerLanes.AsNoTracking().Where(l => l.IdPlayer == id)
                .Select(l => l.IdLaneNavigation.Code).ToListAsync(ct),
            Champions = await context.PlayerChampions.AsNoTracking().Where(c => c.IdPlayer == id).Select(c => new
            {
                Champion = c.IdChampionNavigation.Code,
                Kind = c.IdKindNavigation.Code,
                Lane = c.IdLaneNavigation != null ? c.IdLaneNavigation.Code : null,
            }).ToListAsync(ct),
            Teams = await context.TeamMembers.AsNoTracking().Where(m => m.IdPlayer == id).Select(m => new
            {
                Team = m.IdTeamNavigation.Entitled,
                Rank = m.IdTeamRankNavigation.Code,
                Lane = m.IdLaneNavigation != null ? m.IdLaneNavigation.Code : null,
                m.RosterKind,
                JoinedAt = m.CreationDate,
            }).ToListAsync(ct),
            Applications = await context.TeamApplications.AsNoTracking().Where(a => a.IdPlayer == id).Select(a => new
            {
                Team = a.IdTeamNavigation.Entitled,
                a.Message,
                Status = a.IdStatusNavigation.Code,
                a.CreationDate,
            }).ToListAsync(ct),
            Pictures = await context.PlayerPictures.AsNoTracking().Where(p => p.IdPlayer == id)
                .Select(p => new { p.CreationDate, p.Title, p.Url, p.Share }).ToListAsync(ct),
            Videos = await context.PlayerVideos.AsNoTracking().Where(v => v.IdPlayer == id)
                .Select(v => new { v.CreationDate, v.Title, v.Url, v.Share }).ToListAsync(ct),
            Streams = await context.PlayerStreams.AsNoTracking().Where(s => s.IdPlayer == id)
                .Select(s => new { s.CreationDate, s.Description, s.Url, s.Share }).ToListAsync(ct),
            Ads = await context.LfgAds.AsNoTracking().Where(a => a.IdPlayer == id)
                .Select(a => new { a.CreationDate, a.Kind, a.Title, a.Body, a.ExpiresAt }).ToListAsync(ct),
            Posts = await context.GamePosts.AsNoTracking().Where(p => p.IdPlayer == id).Select(p => new
            {
                p.CreationDate,
                Team = p.IdTeamNavigation.Entitled,
                p.Body,
                Status = p.IdStatusNavigation.Code,
                p.ModerationReason,
            }).ToListAsync(ct),
        };
    }

    public async Task<IReadOnlyList<AccountLeadership>> ListLeadershipsAsync(Guid accountId, CancellationToken ct = default)
    {
        var id = await FindPlayerIdAsync(accountId, ct);
        if (id == 0)
            return [];

        var teams = await context.Teams.AsNoTracking().Where(t => t.IdCaptain == id)
            .OrderBy(t => t.Entitled).Select(t => new { t.Id, t.Entitled }).ToListAsync(ct);
        var leaderships = new List<AccountLeadership>(teams.Count);
        foreach (var team in teams)
        {
            var successor = await FindSuccessorAsync(team.Id, id, ct);
            leaderships.Add(new AccountLeadership
            {
                Group = team.Entitled,
                Successor = successor is null ? null : await NameOfAsync(successor.IdPlayer, ct),
            });
        }

        return leaderships;
    }

    public async Task EraseAsync(Guid accountId, Guid userPublicId, CancellationToken ct = default)
    {
        foreach (var player in await context.Players
                     .Where(p => p.IdKeycloak == accountId || p.PlatformUserPublicId == userPublicId).ToListAsync(ct))
        {
            var transferred = new List<Team>();
            var disbanded = new List<Guid>();
            await StageTeamsAsync(player.Id, transferred, disbanded, ct);
            await StageRowsAsync(player.Id, ct);
            context.Players.Remove(player);
            await context.SaveChangesAsync(ct);

            foreach (var team in transferred)
            {
                await whispers.OnUpdatedAsync(team, ct);
                await notifications.OnCaptaincyReceivedAsync(team, ct);
            }

            foreach (var publicId in disbanded)
                await whispers.OnDisbandedAsync(publicId, ct);
        }
    }

    private Task<int> FindPlayerIdAsync(Guid accountId, CancellationToken ct) =>
        context.Players.AsNoTracking().Where(p => p.IdKeycloak == accountId).Select(p => p.Id).FirstOrDefaultAsync(ct);

    /// <summary>
    /// A team goes to its highest-ranked player, the oldest one on a tie. Coach and manager do not play: they only
    /// take over when no player is left. Without anybody, the team is disbanded.
    /// </summary>
    private async Task<TeamMember?> FindSuccessorAsync(int teamId, int playerId, CancellationToken ct)
    {
        var members = await context.TeamMembers
            .Include(m => m.IdTeamRankNavigation)
            .Where(m => m.IdTeam == teamId && m.IdPlayer != playerId)
            .ToListAsync(ct);

        return members
            .OrderByDescending(m => TeamRankCodes.IsPlayerSlot(m.IdTeamRankNavigation.Code))
            .ThenByDescending(m => TeamAuth.Weight(m.IdTeamRankNavigation.Code))
            .ThenBy(m => m.CreationDate)
            .ThenBy(m => m.Id)
            .FirstOrDefault();
    }

    private async Task<string> NameOfAsync(int playerId, CancellationToken ct)
    {
        var player = await context.Players.AsNoTracking().Where(p => p.Id == playerId).Select(p => new
        {
            p.GameName,
            Nickname = context.PlatformUserSnapshots
                .Where(s => s.PlatformUserPublicId == p.PlatformUserPublicId).Select(s => s.Nickname).FirstOrDefault(),
        }).FirstAsync(ct);

        // Never empty: the team would look disbanded.
        return new[] { player.Nickname, player.GameName }.FirstOrDefault(n => !string.IsNullOrEmpty(n)) ?? "?";
    }

    private async Task StageTeamsAsync(int playerId, List<Team> transferred, List<Guid> disbanded, CancellationToken ct)
    {
        foreach (var team in await context.Teams.Where(t => t.IdCaptain == playerId).ToListAsync(ct))
        {
            if (await FindSuccessorAsync(team.Id, playerId, ct) is not { } successor)
            {
                await TeamRemoval.StageAsync(context, team, ct);
                disbanded.Add(team.PublicId);
                continue;
            }

            var now = DateTime.UtcNow;
            successor.IdTeamRank = await TeamAuth.RequireRankIdAsync(context, TeamRankCodes.Captain, ct);
            successor.ModificationDate = now;
            team.IdCaptain = successor.IdPlayer;
            team.ModificationDate = now;
            transferred.Add(team);
        }
    }

    private async Task StageRowsAsync(int id, CancellationToken ct)
    {
        context.TeamMembers.RemoveRange(await context.TeamMembers.Where(m => m.IdPlayer == id).ToListAsync(ct));
        context.TeamApplications.RemoveRange(await context.TeamApplications.Where(a => a.IdPlayer == id).ToListAsync(ct));
        context.GamePosts.RemoveRange(await context.GamePosts.Where(p => p.IdPlayer == id).ToListAsync(ct));
        context.LfgAds.RemoveRange(await context.LfgAds.Where(a => a.IdPlayer == id).ToListAsync(ct));
        context.PlayerLanes.RemoveRange(await context.PlayerLanes.Where(l => l.IdPlayer == id).ToListAsync(ct));
        context.PlayerChampions.RemoveRange(await context.PlayerChampions.Where(c => c.IdPlayer == id).ToListAsync(ct));
        context.PlayerPictures.RemoveRange(await context.PlayerPictures.Where(p => p.IdPlayer == id).ToListAsync(ct));
        context.PlayerVideos.RemoveRange(await context.PlayerVideos.Where(v => v.IdPlayer == id).ToListAsync(ct));
        context.PlayerStreams.RemoveRange(await context.PlayerStreams.Where(s => s.IdPlayer == id).ToListAsync(ct));

        // What they reviewed belongs to others: only the reviewer's name goes.
        foreach (var reviewed in await context.TeamApplications.Where(a => a.IdReviewer == id).ToListAsync(ct))
            reviewed.IdReviewer = null;
        foreach (var moderated in await context.GamePosts.Where(p => p.IdModerator == id).ToListAsync(ct))
            moderated.IdModerator = null;
    }
}
