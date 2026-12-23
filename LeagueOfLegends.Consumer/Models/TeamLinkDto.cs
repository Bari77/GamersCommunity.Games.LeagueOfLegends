using GamersCommunity.Core.Links;

namespace LeagueOfLegends.Consumer.Models;

public sealed class TeamLinkDto : LinkDto
{
    public Guid TeamPublicId { get; init; }
}
