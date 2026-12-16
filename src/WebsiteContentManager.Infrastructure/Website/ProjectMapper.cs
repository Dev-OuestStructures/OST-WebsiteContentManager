using WebsiteContentManager.Domain.Affaires;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Infrastructure.Website;

/// <summary>Conversions entre le JSON de l'API et le domaine.</summary>
internal static class ProjectMapper
{
    public static WebsiteCatalog ToDomain(CatalogDto dto, Uri baseUrl) => new(
        dto.Types.Select(ToDomain).ToList(),
        dto.Materials.Select(ToDomain).ToList(),
        dto.Projects.Select(project => ToDomain(project, baseUrl)).ToList())
    {
        Version = dto.Version,
    };

    public static WebProject ToDomain(ProjectDto dto, Uri baseUrl)
    {
        string Absolute(string url) => new Uri(baseUrl, url).ToString();

        var content = new ProjectContent
        {
            Title = dto.Title,
            Year = dto.Year,
            InProgress = dto.InProgress,
            Published = dto.Published,
            Mission = dto.Mission,
            Cost = dto.Cost,
            Description = dto.Description,
            Thumbnail = new ImageRef(dto.Thumbnail, Absolute(dto.ImageUrls.Thumbnail)),
            Hero = dto.HeroImage is null || dto.ImageUrls.Hero is null
                ? null
                : new ImageRef(dto.HeroImage, Absolute(dto.ImageUrls.Hero)),
            Gallery = dto.Gallery
                .Zip(dto.ImageUrls.Gallery, (reference, url) => new ImageRef(reference, Absolute(url)))
                .ToList(),
            Types = dto.Types,
            Materials = dto.Materials,
            Architects = dto.Architects,
            Owners = dto.Owners,
            Contractors = dto.Contractors,
            Location = dto.Location is null ? null : new GeoPoint(dto.Location.Lat, dto.Location.Lng),
        };
        AffaireCode.TryParse(dto.AffaireCode, out var code);
        return new WebProject(dto.Slug, dto.Position, code, Absolute(dto.Url), content)
        {
            Id = dto.Id,
            PreviewUrl = dto.PreviewUrl is null ? null : Absolute(dto.PreviewUrl),
        };
    }

    public static ProjectPayloadDto ToPayload(ProjectContent content, string? slug) => new(
        slug,
        content.Title,
        content.InProgress,
        content.Published,
        content.Year,
        content.Mission,
        content.Cost,
        content.Description,
        content.Thumbnail.Ref,
        content.Hero?.Ref,
        content.Gallery.Select(image => image.Ref).ToList(),
        content.Types,
        content.Materials,
        content.Architects,
        content.Owners,
        content.Contractors,
        content.Location is { } point ? new GeoPointDto(point.Latitude, point.Longitude) : null);

    private static Category ToDomain(CategoryDto dto) => new(dto.Slug, dto.Label);
}
