using WebsiteContentManager.Application.Abstractions;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Infrastructure.Website;

/// <summary>Diaporama de l'accueil (/api/v1/accueil) et ses photos.</summary>
internal sealed class HomeCarouselClient(WebsiteApi api) : IHomeCarouselGateway
{
    private const string Carousel = "api/v1/accueil/diaporama";
    private const string Images = "api/v1/accueil/images";
    private const string OutdatedWebsite =
        "La version en ligne du site ne permet pas encore de gérer le diaporama depuis l'application : elle doit être mise à jour.";

    public Task<HomeCarousel> GetCarouselAsync(CancellationToken cancellationToken) =>
        Send(HttpMethod.Get, null, cancellationToken);

    public Task<HomeCarousel> SaveCarouselAsync(bool isVisible, IReadOnlyList<HomeSlide> slides, string previousVersion, CancellationToken cancellationToken) =>
        Send(
            HttpMethod.Put,
            new SaveCarouselRequest(isVisible, [.. slides.Select(slide => new SlideDto(slide.Title, slide.Path, slide.Image.Ref))], previousVersion),
            cancellationToken);

    public Task<ImageRef> UploadSlideImageAsync(byte[] jpeg, CancellationToken cancellationToken) =>
        api.UploadImageAsync(Images, jpeg, cancellationToken);

    public Task DiscardSlideImageAsync(ImageRef image, CancellationToken cancellationToken) =>
        api.DiscardImageAsync(Images, image, cancellationToken);

    private async Task<HomeCarousel> Send(HttpMethod method, object? body, CancellationToken cancellationToken)
    {
        var dto = await api.SendAsync<CarouselDto>(method, Carousel, body, cancellationToken, OutdatedWebsite).ConfigureAwait(false);
        return new HomeCarousel(
            dto.Visible,
            [.. dto.Slides.Select(slide => new HomeSlide(slide.Title, slide.Path, new ImageRef(slide.ImageSrc, api.Absolute(slide.ImageSrc))))],
            dto.MaxSlides,
            dto.Version,
            api.BaseUrl.ToString());
    }
}
