using WebsiteContentManager.Application.Abstractions;
using WebsiteContentManager.Application.Editing;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Application.Home;

/// <summary>
/// Enregistre le diaporama de l'accueil. Une photo qui n'est pas déjà dans le
/// diaporama est copiée : modifier ensuite la fiche du projet ne change pas
/// l'accueil. En cas d'échec, les copies sont retirées du site.
/// </summary>
public sealed class CarouselPublisher(IHomeCarouselGateway website, IImageReader imageReader, IImageProcessor imageProcessor)
{
    /// <summary>Avancement affiché à la fin de la préparation des photos, avant l'enregistrement.</summary>
    private const int PhotosEndPercent = 90;

    /// <param name="current">Diaporama du site sur lequel le brouillon est construit.</param>
    public async Task<HomeCarousel> PublishAsync(
        HomeCarousel current,
        CarouselDraft draft,
        IProgress<PublishProgress>? progress,
        CancellationToken cancellationToken)
    {
        var errors = draft.Validate(current.MaxSlides);
        if (errors.Count > 0)
        {
            throw new DraftInvalidException(errors);
        }

        var inPlace = current.Slides.Select(slide => slide.Image).ToHashSet();
        var uploaded = new List<ImageRef>();
        try
        {
            var slides = new List<HomeSlide>();
            foreach (var slide in draft.Slides)
            {
                progress?.Report(PublishProgress.Between("Préparation des photos", slides.Count, draft.Slides.Count, 0, PhotosEndPercent));
                if (slide.Image is not DraftImage.Online { Image: var image } || !inPlace.Contains(image))
                {
                    var source = await imageReader.ReadAsync(slide.Image, cancellationToken).ConfigureAwait(false);
                    image = await website.UploadSlideImageAsync(imageProcessor.Shrink(source, ImageSizes.SlideMaxSide), cancellationToken).ConfigureAwait(false);
                    uploaded.Add(image);
                }

                slides.Add(new HomeSlide(slide.Title.Trim(), slide.Path, image));
            }

            progress?.Report(PublishProgress.SavingOnWebsite);
            return await website.SaveCarouselAsync(draft.IsVisible, slides, current.Version, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await UploadCleanup.DiscardQuietly(uploaded, website.DiscardSlideImageAsync).ConfigureAwait(false);
            throw;
        }
    }
}
