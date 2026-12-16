using System.Net;
using WebsiteContentManager.Application.Abstractions;

namespace WebsiteContentManager.Infrastructure.Website;

/// <summary>Changement de la clé API : vérifiée auprès du site avant d'être gardée.</summary>
internal sealed class WebsiteKey(WebsiteApi api, ApiKeyStore store) : IWebsiteKey
{
    private const int EndingLength = 4;
    /// <summary>En dessous, quatre caractères en diraient trop (le site exige 32 caractères).</summary>
    private const int ShortestHintedKey = 16;
    private static readonly TimeSpan CheckTimeout = TimeSpan.FromSeconds(20);

    public WebsiteKeyOrigin Origin => store.IsCustom ? WebsiteKeyOrigin.User
        : store.HasConfigured ? WebsiteKeyOrigin.Configuration
        : WebsiteKeyOrigin.None;

    public string? Ending => store.Current.Length >= ShortestHintedKey ? store.Current[^EndingLength..] : null;

    public bool CanRestore => store is { IsCustom: true, HasConfigured: true };

    public async Task ChangeAsync(string key, CancellationToken cancellationToken)
    {
        var candidate = key.Trim();
        // Seuls caractères permis dans un en-tête HTTP ; un espace trahit un mauvais copier-coller.
        if (candidate.Length == 0 || candidate.Any(character => character is <= ' ' or > '~'))
        {
            throw new ArgumentException("Une clé API ne contient ni espace ni accent : copiez-la à nouveau.");
        }

        await CheckAsync(candidate, cancellationToken).ConfigureAwait(false);
        store.Save(candidate);
    }

    public void Restore() => store.Restore();

    private async Task CheckAsync(string key, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(CheckTimeout);
        try
        {
            await api.CheckTokenAsync(key, timeout.Token).ConfigureAwait(false);
        }
        catch (WebsiteApiException exception) when (exception.Status == HttpStatusCode.Unauthorized)
        {
            throw new WebsiteApiException(exception.Status, "Le site refuse cette clé : vérifiez qu'elle est complète et à jour.");
        }
        catch (Exception exception) when (exception is HttpRequestException ||
                                          (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            throw new TimeoutException("Le site ne répond pas : la clé n'a pas pu être vérifiée. Réessayez plus tard.", exception);
        }
    }
}
