using GamersCommunity.Core.Notifications;
using LeagueOfLegends.Consumer.Models;
using LeagueOfLegends.Database.Context;
using LeagueOfLegends.Database.Models;
using Microsoft.EntityFrameworkCore;

namespace LeagueOfLegends.Consumer.Integration;

/// <summary>
/// Team events sent to the platform notification center. Kinds are declared in <c>game.json</c>.
/// </summary>
public sealed class TeamNotifications(LeagueOfLegendsDbContext context, IGameNotifier notifier) : ITeamNotifications
{
    public const string ApplicationReceived = "team_application";
    public const string ApplicationReviewed = "team_application_reviewed";
    public const string CaptaincyReceived = "team_captaincy";

    /// <summary>
    /// Ranks that may review an application (see <c>TeamApplicationsService</c>).
    /// </summary>
    private static readonly string[] Reviewers = [TeamRankCodes.Captain, TeamRankCodes.Manager, TeamRankCodes.Coach];

    public async Task OnApplicationCreatedAsync(TeamApplicationDto application, int teamId, CancellationToken ct)
    {
        var reviewers = await context.TeamMembers.AsNoTracking()
            .Where(m => m.IdTeam == teamId
                        && Reviewers.Contains(m.IdTeamRankNavigation.Code)
                        && m.IdPlayerNavigation.PlatformUserPublicId != null
                        && m.IdPlayerNavigation.PlatformUserPublicId != application.PlatformUserPublicId)
            .Select(m => m.IdPlayerNavigation.PlatformUserPublicId!.Value)
            .Distinct()
            .ToListAsync(ct);

        await notifier.NotifyAsync(
            new GameNotification
            {
                Kind = ApplicationReceived,
                Recipients = reviewers,
                Title = new Dictionary<string, string>
                {
                    ["en"] = $"New application to {application.TeamName}",
                    ["fr"] = $"Nouvelle candidature pour {application.TeamName}",
                },
                Body = new Dictionary<string, string>
                {
                    ["en"] = $"{application.Nickname} wants to join the team.",
                    ["fr"] = $"{application.Nickname} souhaite rejoindre l'équipe.",
                },
                Path = $"/teams/{application.TeamPublicId}",
            },
            ct);
    }

    public Task OnApplicationReviewedAsync(TeamApplicationDto application, bool accepted, CancellationToken ct) =>
        notifier.NotifyAsync(
            new GameNotification
            {
                Kind = ApplicationReviewed,
                Recipients = [application.PlatformUserPublicId],
                Title = accepted
                    ? new Dictionary<string, string>
                    {
                        ["en"] = $"Welcome to {application.TeamName}",
                        ["fr"] = $"Bienvenue dans {application.TeamName}",
                    }
                    : new Dictionary<string, string>
                    {
                        ["en"] = $"Application to {application.TeamName} declined",
                        ["fr"] = $"Candidature pour {application.TeamName} refusée",
                    },
                Body = accepted
                    ? new Dictionary<string, string>
                    {
                        ["en"] = "Your application was accepted.",
                        ["fr"] = "Votre candidature a été acceptée.",
                    }
                    : new Dictionary<string, string>
                    {
                        ["en"] = "The team did not accept your application.",
                        ["fr"] = "L'équipe n'a pas accepté votre candidature.",
                    },
                Path = $"/teams/{application.TeamPublicId}",
            },
            ct);

    public async Task OnCaptaincyReceivedAsync(Team team, CancellationToken ct)
    {
        var captain = await context.Players.AsNoTracking()
            .Where(p => p.Id == team.IdCaptain)
            .Select(p => p.PlatformUserPublicId)
            .FirstOrDefaultAsync(ct);
        if (captain is not { } recipient)
            return;

        await notifier.NotifyAsync(
            new GameNotification
            {
                Kind = CaptaincyReceived,
                Recipients = [recipient],
                Title = new Dictionary<string, string>
                {
                    ["en"] = $"You now lead {team.Entitled}",
                    ["fr"] = $"Vous dirigez maintenant {team.Entitled}",
                },
                Body = new Dictionary<string, string>
                {
                    ["en"] = "The former captain deleted their account. You are the new captain.",
                    ["fr"] = "L'ancien capitaine a supprimé son compte. Vous êtes le nouveau capitaine.",
                },
                Path = $"/teams/{team.PublicId}",
            },
            ct);
    }
}
