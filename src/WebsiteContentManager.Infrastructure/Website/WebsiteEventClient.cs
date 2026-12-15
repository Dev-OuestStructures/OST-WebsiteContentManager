using System.Net;
using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Text.Json;
using WebsiteContentManager.Application.Abstractions;

namespace WebsiteContentManager.Infrastructure.Website;

/// <summary>
/// Flux d'événements du site (SSE, GET /api/v1/evenements). Le site envoie un
/// « ping » toutes les 20 secondes : un silence prolongé signifie que la
/// connexion est morte, même si Windows la croit encore ouverte (veille).
/// </summary>
internal sealed class WebsiteEventClient(HttpClient http, WebsiteOptions options) : IWebsiteEvents
{
    /// <summary>Événements suivis ; les autres (« ping ») ne servent qu'à prouver que la connexion vit.</summary>
    private static readonly Dictionary<string, WebsiteContent> Contents = new()
    {
        ["catalogue"] = WebsiteContent.Projects,
        ["diaporama"] = WebsiteContent.HomeCarousel,
    };

    private static readonly TimeSpan LongestSilence = TimeSpan.FromSeconds(60);

    public async IAsyncEnumerable<WebsiteChange> ListenAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using var silence = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        silence.CancelAfter(LongestSilence);
        using var request = options.CreateApiRequest(HttpMethod.Get, "api/v1/evenements");
        using var response = await Guard(
            () => http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, silence.Token), cancellationToken).ConfigureAwait(false);
        EnsureEventStream(response);

        await using var stream = await response.Content.ReadAsStreamAsync(silence.Token).ConfigureAwait(false);
        await using var items = SseParser.Create(stream).EnumerateAsync(silence.Token).GetAsyncEnumerator(silence.Token);
        while (await Guard(() => items.MoveNextAsync().AsTask(), cancellationToken).ConfigureAwait(false))
        {
            silence.CancelAfter(LongestSilence);
            if (Contents.TryGetValue(items.Current.EventType, out var content))
            {
                var change = JsonSerializer.Deserialize<ContentChangedDto>(items.Current.Data, JsonSerializerOptions.Web)!;
                yield return new WebsiteChange(content, change.Version);
            }
        }
    }

    /// <summary>Distingue le silence du site (erreur) de l'arrêt demandé par l'application (annulation).</summary>
    private static async Task<T> Guard<T>(Func<Task<T>> read, CancellationToken cancellationToken)
    {
        try
        {
            return await read().ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("le site ne répond plus");
        }
    }

    private static void EnsureEventStream(HttpResponseMessage response)
    {
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            throw new WebsiteApiException(response.StatusCode, "la version en ligne du site ne l'annonce pas encore");
        }

        if (!response.IsSuccessStatusCode)
        {
            throw new WebsiteApiException(response.StatusCode, $"le site a répondu {(int)response.StatusCode}");
        }
    }
}
