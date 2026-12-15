using System.Threading.Channels;
using WebsiteContentManager.Application.Abstractions;

namespace WebsiteContentManager.Application.Catalog;

/// <summary>
/// Suit les changements du site tant que l'application est ouverte. La
/// connexion est rétablie après une coupure (veille, réseau, déploiement) ; le
/// site annonce alors sa version, ce qui rattrape les changements manqués.
/// </summary>
public sealed class WebsiteWatcher(IWebsiteEvents events, TimeProvider? timeProvider = null)
{
    private static readonly TimeSpan FirstRetryDelay = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan LongestRetryDelay = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Écoute jusqu'à l'annulation. Les deux fonctions sont appelées dans le
    /// contexte de l'appelant (le fil de l'interface pour l'application).
    /// </summary>
    /// <param name="onVersion">Version annoncée. Un échec compte comme une coupure : nouvel essai plus tard.</param>
    /// <param name="onStateChanged">null : suivi actif ; sinon, raison de l'interruption.</param>
    public async Task RunAsync(Func<string, Task> onVersion, Action<string?> onStateChanged, CancellationToken cancellationToken)
    {
        var failures = 0;
        while (!cancellationToken.IsCancellationRequested)
        {
            var reason = "connexion fermée par le site";
            try
            {
                await FollowAsync(
                    async version =>
                    {
                        await onVersion(version);
                        failures = 0;
                        onStateChanged(null);
                    },
                    cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                reason = exception.Message;
            }

            // Une simple coupure, aussitôt rétablie, n'est pas signalée.
            if (++failures > 1)
            {
                onStateChanged(reason);
            }

            try
            {
                await Task.Delay(RetryDelay(failures), timeProvider ?? TimeProvider.System, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    internal static TimeSpan RetryDelay(int failures) =>
        TimeSpan.FromTicks(Math.Min(LongestRetryDelay.Ticks, FirstRetryDelay.Ticks << Math.Min(failures - 1, 10)));

    /// <summary>
    /// Une connexion. Seule la dernière version reçue est gardée pendant un
    /// traitement : une rafale de changements ne provoque pas autant de relectures.
    /// </summary>
    private async Task FollowAsync(Func<string, Task> onVersion, CancellationToken cancellationToken)
    {
        using var connection = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var latest = Channel.CreateBounded<string>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropOldest });
        var reading = ReadAsync(latest.Writer, connection.Token);
        try
        {
            await foreach (var version in latest.Reader.ReadAllAsync(cancellationToken))
            {
                await onVersion(version);
            }
        }
        finally
        {
            await connection.CancelAsync();
            await reading;
        }
    }

    /// <summary>Transmet les annonces ; une erreur de connexion ressort à la lecture du canal.</summary>
    private async Task ReadAsync(ChannelWriter<string> writer, CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var version in events.ListenAsync(cancellationToken).ConfigureAwait(false))
            {
                writer.TryWrite(version);
            }

            writer.Complete();
        }
        catch (Exception exception)
        {
            writer.Complete(exception);
        }
    }
}
