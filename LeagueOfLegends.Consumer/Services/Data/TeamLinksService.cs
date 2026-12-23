using System.Linq.Expressions;
using GamersCommunity.Core.Exceptions;
using GamersCommunity.Core.Links;
using GamersCommunity.Core.Players;
using GamersCommunity.Core.Rabbit;
using GamersCommunity.Core.Serialization;
using LeagueOfLegends.Consumer.Models;
using LeagueOfLegends.Consumer.Security;
using LeagueOfLegends.Database.Context;
using LeagueOfLegends.Database.Models;
using Microsoft.EntityFrameworkCore;

namespace LeagueOfLegends.Consumer.Services.Data;

/// <summary>
/// The shortcuts a team pins on its page: Discord, forum, streams. Read by anyone visiting the
/// sheet, curated by managers (and above) who run the team's settings.
/// </summary>
public sealed class TeamLinksService(LeagueOfLegendsDbContext context)
    : LinksService<LeagueOfLegendsDbContext, TeamLink, TeamLinkDto>(context, "TeamLinks")
{
    protected override async Task<LinkOwner> FindOwnerAsync(BusMessage message, CancellationToken ct)
    {
        var teamPublicId = RequestPayload.Require<TeamLinksRequest>(message).TeamPublicId;
        if (teamPublicId == Guid.Empty)
            throw new BadRequestException("VALIDATION", "Team public id is required");

        var team = await Context.Teams.AsNoTracking()
            .FirstOrDefaultAsync(t => t.PublicId == teamPublicId, ct)
            ?? throw new NotFoundException("TEAM_NOT_FOUND", "Team not found");

        return new LinkOwner(team.Id, team.PublicId);
    }

    protected override async Task<LinkOwner> RequireEditableOwnerAsync(BusMessage message, TeamLink? link, CancellationToken ct)
    {
        var owner = link is null
            ? await FindOwnerAsync(message, ct)
            : await Context.Teams.AsNoTracking()
                .Where(t => t.Id == link.IdTeam)
                .Select(t => new LinkOwner(t.Id, t.PublicId))
                .FirstAsync(ct);

        var caller = await CallerAuth.RequirePlayerAsync<Player>(Context, message, ct);
        await TeamAuth.RequireStandingAsync(Context, owner.Id, caller.Id, TeamRankCodes.Manager, ct);

        return owner;
    }

    protected override Expression<Func<TeamLink, bool>> OwnedBy(int ownerId) => link => link.IdTeam == ownerId;

    protected override TeamLink NewLink(int ownerId) => new() { IdTeam = ownerId };

    protected override TeamLinkDto NewDto(Guid ownerPublicId) => new() { TeamPublicId = ownerPublicId };
}
