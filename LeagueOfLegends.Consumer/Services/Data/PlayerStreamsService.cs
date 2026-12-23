using GamersCommunity.Core.Players;
using LeagueOfLegends.Database.Context;
using LeagueOfLegends.Database.Models;

namespace LeagueOfLegends.Consumer.Services.Data;

public sealed class PlayerStreamsService(LeagueOfLegendsDbContext context)
    : PlayerMediaService<LeagueOfLegendsDbContext, Player, PlayerStream>(context, "PlayerStreams");
