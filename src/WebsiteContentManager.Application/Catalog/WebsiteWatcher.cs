using System.Threading.Channels;
using WebsiteContentManager.Application.Abstractions;

namespace WebsiteContentManager.Application.Catalog;

/// <summary>
/// Suit les changements du site tant que l'application est ouverte. La
/// connexion est rétablie après une coupure (veille, réseau, déploiement) ; le
/// site annonce alors ses versions, ce qui rattrape les changements manqués.
/// </summary>
public sealed class WebsiteWatcher(IWebsiteEvents events, TimeProvider? timeProvider = null)
{
    private static readonly TimeSpan FirstRetryDelay = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan LongestRetryDelay = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Écoute jusqu'à l'annulation. Les deux fonctions sont appelées dans le
    /// contexte de l'appelant (le fil de l'interface pour l'application).
    /// </summary>
    /// <param name="onChange">Version annoncée. Un échec compte comme une coupure : nouvel essai plus tard.</param>
    /// <param name="onStateChanged">null : suivi actif ; sinon, raison de l'interruption.</param>
    public async Task RunAsync(Func<WebsiteChange, Task> onChange, Action<string?> onStateChanged, CancellationToken cancellationToken)
    {
        var failures = 0;
        while (!cancellationToken.IsCancellationRequested)
        {
            var reason = "connexion fermée par le site";
            try
            {
                await FollowAsync(
                    async change =>
                    {
                        await onChange(change);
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
    /// Une connexion. Seule la dernière version de chaque contenu est gardée
    /// pendant un traitement : une rafale de changements ne provoque pas autant
    /// de relectures.
    /// </summary>
    private async Task FollowAsync(Func<WebsiteChange, Task> onChange, CancellationToken cancellationToken)
    {
        using var connection = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var received = Channel.CreateUnbounded<WebsiteChange>();
        var reading = ReadAsync(received.Writer, connection.Token);
        try
        {
            while (await received.Reader.WaitToReadAsync(cancellationToken))
            {
                var latest = new Dictionary<WebsiteContent, WebsiteChange>();
                while (received.Reader.TryRead(out var change))
                {
                    latest[change.Content] = change;
                }

                foreach (var change in latest.Values)
                {
                    await onChange(change);
                }
            }
        }
        finally
        {
            await connection.CancelAsync();
            await reading;
        }
    }

    /// <summary>Transmet les annonces ; une erreur de connexion ressort à la lecture du canal.</summary>
    private async Task ReadAsync(ChannelWriter<WebsiteChange> writer, CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var change in events.ListenAsync(cancellationToken).ConfigureAwait(false))
            {
                writer.TryWrite(change);
            }

            writer.Complete();
        }
        catch (Exception exception)
        {
            writer.Complete(exception);
        }
    }
}
