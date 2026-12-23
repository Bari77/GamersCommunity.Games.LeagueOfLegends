using GamersCommunity.Core.Tests;
using LeagueOfLegends.Database.Context;
using Xunit;

namespace LeagueOfLegends.Tests.Integration;

[Collection(ConsumerCollection.Name)]
public class ConsumerCompositionTests() : ConsumerCompositionTests<LeagueOfLegendsDbContext>(Consumer.Program.Main);
