using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Application.Editing;

/// <summary>Retrait des images déjà envoyées quand l'enregistrement échoue.</summary>
internal static class UploadCleanup
{
    /// <summary>Nettoyage au mieux : une image orpheline n'est pas grave, l'erreur d'origine l'est.</summary>
    public static async Task DiscardQuietly(IEnumerable<ImageRef> images, Func<ImageRef, CancellationToken, Task> discard)
    {
        foreach (var image in images)
        {
            try
            {
                await discard(image, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception)
            {
                // Ignorée volontairement (voir ci-dessus).
            }
        }
    }
}
