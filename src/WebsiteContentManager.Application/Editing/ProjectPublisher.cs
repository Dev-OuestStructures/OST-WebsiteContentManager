using WebsiteContentManager.Application.Abstractions;
using WebsiteContentManager.Domain.Affaires;
using WebsiteContentManager.Domain.Catalog;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Application.Editing;

/// <summary>Brouillon refusé avant tout envoi.</summary>
public sealed class DraftInvalidException(IReadOnlyList<string> errors)
    : Exception(string.Join(Environment.NewLine, errors))
{
    public IReadOnlyList<string> Errors { get; } = errors;
}

/// <summary>
/// Publie un brouillon sur le site : prépare et envoie les nouvelles images
/// (allégées, recadrées), puis crée ou met à jour le projet. En cas d'échec,
/// les images déjà envoyées sont retirées du site : rien n'est laissé à moitié.
/// </summary>
public sealed class ProjectPublisher(IWebsiteGateway website, IImageReader imageReader, IImageProcessor imageProcessor)
{
    /// <summary>Envois simultanés : assez pour aller vite sans saturer la connexion.</summary>
    private const int ParallelUploads = 3;

    public async Task<WebProject> PublishAsync(
        CatalogEntry entry,
        ProjectDraft draft,
        IProgress<PublishProgress>? progress,
        CancellationToken cancellationToken)
    {
        var errors = DraftValidator.Validate(draft, hasCurrentCover: entry.Project is not null);
        if (errors.Count > 0)
        {
            throw new DraftInvalidException(errors);
        }

        var uploaded = new List<ImageRef>();
        try
        {
            var gallery = await UploadGallery(draft.Gallery, uploaded, progress, cancellationToken).ConfigureAwait(false);
            var (thumbnail, hero) = await PrepareCover(entry, draft, uploaded, progress, cancellationToken).ConfigureAwait(false);
            var content = BuildContent(draft, gallery, thumbnail, hero);

            progress?.Report(new PublishProgress("Enregistrement sur le site", 95));
            var project = entry.Project is { } existing
                ? await website.UpdateProjectAsync(existing.Slug, content, cancellationToken).ConfigureAwait(false)
                : await website.CreateProjectAsync(content, entry.Affaire?.Code, position: 0, cancellationToken).ConfigureAwait(false);
            progress?.Report(new PublishProgress("Publié", 100));
            return project;
        }
        catch
        {
            await DiscardQuietly(uploaded).ConfigureAwait(false);
            throw;
        }
    }

    private async Task<IReadOnlyList<ImageRef>> UploadGallery(
        IReadOnlyList<DraftImage> images,
        List<ImageRef> uploaded,
        IProgress<PublishProgress>? progress,
        CancellationToken cancellationToken)
    {
        var result = new ImageRef[images.Count];
        var localCount = images.Count(image => image is DraftImage.Local);
        var done = 0;
        using var throttle = new SemaphoreSlim(ParallelUploads);

        var tasks = images.Select(async (image, index) =>
        {
            if (image is DraftImage.Online online)
            {
                result[index] = online.Image;
                return;
            }

            await throttle.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                var bytes = await imageReader.ReadAsync(image, cancellationToken).ConfigureAwait(false);
                var jpeg = imageProcessor.Shrink(bytes, ImageSizes.GalleryMaxSide);
                var reference = await website.UploadImageAsync(jpeg, cancellationToken).ConfigureAwait(false);
                lock (uploaded)
                {
                    uploaded.Add(reference);
                    done++;
                    progress?.Report(new PublishProgress($"Envoi des photos ({done}/{localCount})", 5 + (80 * done / Math.Max(1, localCount))));
                }

                result[index] = reference;
            }
            finally
            {
                throttle.Release();
            }
        });
        await Task.WhenAll(tasks).ConfigureAwait(false);
        return result;
    }

    private async Task<(ImageRef Thumbnail, ImageRef? Hero)> PrepareCover(
        CatalogEntry entry,
        ProjectDraft draft,
        List<ImageRef> uploaded,
        IProgress<PublishProgress>? progress,
        CancellationToken cancellationToken)
    {
        if (draft.Cover is null)
        {
            // Image principale inchangée : on garde celles du site.
            var current = entry.Project!.Content;
            return (current.Thumbnail, current.Hero);
        }

        progress?.Report(new PublishProgress("Préparation de l'image principale", 88));
        var source = await imageReader.ReadAsync(draft.Cover, cancellationToken).ConfigureAwait(false);
        var thumbnail = await Upload(imageProcessor.CropToFill(source, ImageSizes.Thumbnail), uploaded, cancellationToken).ConfigureAwait(false);
        var hero = await Upload(imageProcessor.CropToFill(source, ImageSizes.Hero), uploaded, cancellationToken).ConfigureAwait(false);
        return (thumbnail, hero);
    }

    private async Task<ImageRef> Upload(byte[] jpeg, List<ImageRef> uploaded, CancellationToken cancellationToken)
    {
        var reference = await website.UploadImageAsync(jpeg, cancellationToken).ConfigureAwait(false);
        lock (uploaded)
        {
            uploaded.Add(reference);
        }

        return reference;
    }

    internal static ProjectContent BuildContent(ProjectDraft draft, IReadOnlyList<ImageRef> gallery, ImageRef thumbnail, ImageRef? hero) => new()
    {
        Title = draft.Title.Trim(),
        Year = draft.Year,
        InProgress = draft.InProgress,
        Published = draft.Published,
        Mission = NullIfBlank(draft.Mission),
        Cost = NullIfBlank(draft.Cost),
        Description = draft.Description.Trim(),
        Thumbnail = thumbnail,
        Hero = hero,
        Gallery = gallery,
        Types = draft.Types.Order().ToList(),
        Materials = draft.Materials.Order().ToList(),
        Architects = draft.SelectedPartners(PartnerRole.Architect).ToList(),
        Owners = draft.SelectedPartners(PartnerRole.Owner).ToList(),
        Contractors = draft.SelectedPartners(PartnerRole.Contractor).ToList(),
        Location = draft.Location,
    };

    private static string? NullIfBlank(string text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    /// <summary>Nettoyage au mieux : une image orpheline n'est pas grave, l'erreur d'origine l'est.</summary>
    private async Task DiscardQuietly(IEnumerable<ImageRef> images)
    {
        foreach (var image in images)
        {
            try
            {
                await website.DiscardImageAsync(image, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception)
            {
                // Ignorée volontairement (voir ci-dessus).
            }
        }
    }
}
