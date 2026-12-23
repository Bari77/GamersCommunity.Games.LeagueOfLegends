using GamersCommunity.Core.Tests;
using LeagueOfLegends.Database.Context;

namespace LeagueOfLegends.Tests.Integration;

public sealed class ConsumerFixture() : ConsumerFixture<LeagueOfLegendsDbContext>(Consumer.Program.Main);
