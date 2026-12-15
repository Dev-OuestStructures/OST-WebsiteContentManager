using System.Runtime.CompilerServices;
using WebsiteContentManager.Application.Abstractions;
using WebsiteContentManager.Application.Catalog;

namespace WebsiteContentManager.Application.Tests;

public sealed class WebsiteWatcherTests
{
    [Fact]
    public async Task Se_reconnecte_et_ne_signale_que_les_coupures_qui_durent()
    {
        using var closing = new CancellationTokenSource();
        var events = new ScriptedEvents(closing, ["v1"], [], [], ["v2"]);
        var versions = new List<string>();
        var states = new List<string?>();

        await new WebsiteWatcher(events, new ImmediateTime()).RunAsync(
            version =>
            {
                versions.Add(version);
                return Task.CompletedTask;
            },
            states.Add,
            closing.Token);

        Assert.Equal(["v1", "v2"], versions);
        // Connecté, 1re coupure passée sous silence, échecs répétés signalés, rétabli.
        Assert.Equal([null, "coupé", "coupé", null], states.Take(4));
    }

    [Fact]
    public async Task Une_relecture_en_echec_est_retentee()
    {
        using var closing = new CancellationTokenSource();
        var events = new ScriptedEvents(closing, ["v1"], ["v1"]);
        var attempts = 0;

        await new WebsiteWatcher(events, new ImmediateTime()).RunAsync(
            _ => ++attempts == 1 ? throw new InvalidOperationException("site en panne") : Task.CompletedTask,
            _ => { },
            closing.Token);

        Assert.Equal(2, attempts);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(4, 8)]
    [InlineData(50, 60)]
    public void Les_essais_s_espacent_jusqu_a_une_minute(int failures, int seconds) =>
        Assert.Equal(TimeSpan.FromSeconds(seconds), WebsiteWatcher.RetryDelay(failures));

    /// <summary>Une liste de versions par connexion, puis coupure ; après la dernière, l'application se ferme.</summary>
    private sealed class ScriptedEvents(CancellationTokenSource closing, params string[][] connections) : IWebsiteEvents
    {
        private int connection;

        public async IAsyncEnumerable<string> ListenAsync([EnumeratorCancellation] CancellationToken cancellationToken)
        {
            if (connection == connections.Length)
            {
                await closing.CancelAsync();
                cancellationToken.ThrowIfCancellationRequested();
            }

            foreach (var version in connections[connection++])
            {
                yield return version;
            }

            await Task.Yield();
            throw new IOException("coupé");
        }
    }

    /// <summary>Les délais s'écoulent aussitôt.</summary>
    private sealed class ImmediateTime : TimeProvider
    {
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
            base.CreateTimer(callback, state, dueTime == Timeout.InfiniteTimeSpan ? dueTime : TimeSpan.Zero, period);
    }
}
