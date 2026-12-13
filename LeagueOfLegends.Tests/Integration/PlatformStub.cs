using System.Collections.Concurrent;
using GamersCommunity.Core.Platform;
using GamersCommunity.Core.Rabbit;
using Microsoft.Extensions.Options;

namespace LeagueOfLegends.Tests.Integration;

/// <summary>
/// Answers on the Platform queue: nobody is sanctioned, everybody is friends, every Whispers channel is accepted.
/// </summary>
internal sealed class PlatformStub : IAsyncDisposable
{
    private readonly ConcurrentQueue<string> _calls = new();
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _listening;

    public PlatformStub(RabbitMQSettings broker)
    {
        var router = new BusRouter(
        [
            new PlatformStubService("Users", _calls, """{"banned":false,"activeMute":null}"""),
            new PlatformStubService("Friends", _calls, """{"areFriends":true}"""),
            new PlatformStubService("Conversations", _calls, "true"),
        ]);
        _listening = new PlatformStubConsumer(Options.Create(broker), router) { QUEUE = PlatformQueues.Default }
            .StartListeningAsync(_stop.Token);
    }

    public IReadOnlyCollection<string> Calls => _calls;

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        await _listening;
        _stop.Dispose();
    }
}
