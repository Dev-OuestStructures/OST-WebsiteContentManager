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
    private const int MaxCachedPreviews = 600;

    private readonly ConcurrentDictionary<string, Task<Bitmap?>> cache = new();
    private readonly SemaphoreSlim throttle = new(4);

    public Task<Bitmap?> LoadAsync(DraftImage image)
    {
        if (cache.Count > MaxCachedPreviews)
        {
            cache.Clear();
        }

        return cache.GetOrAdd(image.Source, _ => Task.Run(() => Load(image)));
    }

    private async Task<Bitmap?> Load(DraftImage image)
    {
        await throttle.WaitAsync().ConfigureAwait(false);
        try
        {
            var bytes = await reader.ReadAsync(image, CancellationToken.None).ConfigureAwait(false);
            using var stream = new MemoryStream(processor.Shrink(bytes, PreviewSide));
            return new Bitmap(stream);
        }
        catch (Exception)
        {
            // Image illisible ou absente : la vignette affichera un pictogramme.
            cache.TryRemove(image.Source, out _);
            return null;
        }
        finally
        {
            throttle.Release();
        }
    }
}
