using System.Collections.Concurrent;
using Avalonia.Media.Imaging;
using WebsiteContentManager.Application.Abstractions;
using WebsiteContentManager.Application.Editing;

namespace WebsiteContentManager.Desktop.Services;

/// <summary>
/// Aperçus d'images (petits, redressés) chargés hors du fil de l'interface,
/// quelques-uns à la fois, et gardés en cache pour la session.
/// </summary>
public sealed class ImagePreviewLoader(IImageReader reader, IImageProcessor processor)
{
    private const int PreviewSide = 360;
    private const int LargePreviewSide = 1400;
    private const int MaxCachedPreviews = 600;

    private readonly ConcurrentDictionary<string, Task<Bitmap?>> cache = new();
    private readonly SemaphoreSlim throttle = new(4);

    public Task<Bitmap?> LoadAsync(DraftImage image)
    {
        if (cache.Count > MaxCachedPreviews)
        {
            cache.Clear();
        }

        return cache.GetOrAdd(image.Source, _ => Task.Run(() => LoadInTurn(image)));
    }

    /// <summary>
    /// Grand aperçu (photo en tête de fiche) : trop lourd pour être gardé en
    /// cache, et chargé sans attendre son tour derrière les vignettes.
    /// </summary>
    public Task<Bitmap?> LoadLargeAsync(DraftImage image) => Task.Run(() => Load(image, LargePreviewSide));

    private async Task<Bitmap?> LoadInTurn(DraftImage image)
    {
        await throttle.WaitAsync().ConfigureAwait(false);
        try
        {
            var preview = await Load(image, PreviewSide).ConfigureAwait(false);
            if (preview is null)
            {
                cache.TryRemove(image.Source, out _);
            }

            return preview;
        }
        finally
        {
            throttle.Release();
        }
    }

    private async Task<Bitmap?> Load(DraftImage image, int side)
    {
        try
        {
            var bytes = await reader.ReadAsync(image, CancellationToken.None).ConfigureAwait(false);
            using var stream = new MemoryStream(processor.Shrink(bytes, side));
            return new Bitmap(stream);
        }
        catch (Exception)
        {
            // Image illisible ou absente : la vignette affichera un pictogramme.
            return null;
        }
    }
}
