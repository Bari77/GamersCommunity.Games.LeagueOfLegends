using LeagueOfLegends.Consumer.Models;
using LeagueOfLegends.Database.Models;

namespace LeagueOfLegends.Consumer.Integration;

/// <summary>
/// Tells the players concerned about team applications, through the platform notification center. Never throws.
/// </summary>
public interface ITeamNotifications
{
    /// <summary>
    /// Tells the team's staff and captain, who can review it, that someone applied.
    /// </summary>
    Task OnApplicationCreatedAsync(TeamApplicationDto application, int teamId, CancellationToken ct);

    /// <summary>
    /// Tells the applicant how their application was answered.
    /// </summary>
    Task OnApplicationReviewedAsync(TeamApplicationDto application, bool accepted, CancellationToken ct);

    /// <summary>
    /// Tells the new captain that the team is theirs, after the former one deleted their account.
    /// </summary>
    Task OnCaptaincyReceivedAsync(Team team, CancellationToken ct);
}
