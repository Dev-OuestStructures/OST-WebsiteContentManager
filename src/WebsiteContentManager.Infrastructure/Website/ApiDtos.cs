namespace WebsiteContentManager.Infrastructure.Website;

// Formes JSON de l'API du site (src/content-api/*.ts). Noms en camelCase côté JSON.

internal sealed record CatalogDto(List<CategoryDto> Types, List<CategoryDto> Materials, List<ProjectDto> Projects, string? Version = null);

/// <summary>Événement du flux du site annonçant la nouvelle version d'un contenu.</summary>
internal sealed record ContentChangedDto(string Version);

internal sealed record CategoryDto(string Slug, string Label);

internal sealed record GeoPointDto(double Lat, double Lng);

internal sealed record ImageUrlsDto(string Thumbnail, string? Hero, List<string> Gallery);

internal sealed record ProjectDto(
    string Slug,
    string Title,
    bool InProgress,
    bool Published,
    int Year,
    string? Mission,
    string? Cost,
    string Description,
    string Thumbnail,
    string? HeroImage,
    List<string> Gallery,
    List<string> Types,
    List<string> Materials,
    List<string> Architects,
    List<string> Owners,
    List<string> Contractors,
    GeoPointDto? Location,
    string? AffaireCode,
    int Position,
    string Url,
    ImageUrlsDto ImageUrls,
    int Id = 0,
    string? PreviewUrl = null);

internal sealed record ProjectPayloadDto(
    string? Slug,
    string Title,
    bool InProgress,
    bool Published,
    int Year,
    string? Mission,
    string? Cost,
    string Description,
    string Thumbnail,
    string? HeroImage,
    IReadOnlyList<string> Gallery,
    IReadOnlyList<string> Types,
    IReadOnlyList<string> Materials,
    IReadOnlyList<string> Architects,
    IReadOnlyList<string> Owners,
    IReadOnlyList<string> Contractors,
    GeoPointDto? Location);

internal sealed record CreateProjectRequest(ProjectPayloadDto Project, string? AffaireCode, int Position);

internal sealed record UpdateProjectRequest(ProjectPayloadDto Project);

internal sealed record LinkAffaireRequest(string? AffaireCode);

internal sealed record ReorderProjectsRequest(IReadOnlyList<string> Slugs, IReadOnlyList<string> PreviousSlugs);

internal sealed record SlideDto(string Title, string Path, string ImageSrc);

internal sealed record CarouselDto(bool Visible, List<SlideDto> Slides, int MaxSlides, string Version);

internal sealed record SaveCarouselRequest(bool Visible, IReadOnlyList<SlideDto> Slides, string PreviousVersion);

internal sealed record UploadedImageDto(string Ref, string Url);

internal sealed record ErrorDto(string? Message);
