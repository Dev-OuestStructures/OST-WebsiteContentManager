using WebsiteContentManager.Domain.Affaires;

namespace WebsiteContentManager.Domain.Website;

/// <summary>Contenu d'un projet sur le site (fiche et vignette de la page Projets).</summary>
public sealed record ProjectContent
{
    public required string Title { get; init; }
    public required int Year { get; init; }
    public bool InProgress { get; init; }
    public bool Published { get; init; }
    public string? Mission { get; init; }
    /// <summary>Coût tel qu'affiché : « 12 000 000 € ».</summary>
    public string? Cost { get; init; }
    public string Description { get; init; } = string.Empty;
    /// <summary>Vignette de la page Projets (recadrée 327 × 271).</summary>
    public required ImageRef Thumbnail { get; init; }
    /// <summary>Grande image d'en-tête de la fiche (1183 × 622).</summary>
    public ImageRef? Hero { get; init; }
    public IReadOnlyList<ImageRef> Gallery { get; init; } = [];
    public IReadOnlyList<string> Types { get; init; } = [];
    public IReadOnlyList<string> Materials { get; init; } = [];
    public IReadOnlyList<string> Architects { get; init; } = [];
    public IReadOnlyList<string> Owners { get; init; } = [];
    public IReadOnlyList<string> Contractors { get; init; } = [];
    public GeoPoint? Location { get; init; }

    public int PartnerCount => Architects.Count + Owners.Count + Contractors.Count;

    /// <summary>Images visibles sur la fiche : la galerie, ou à défaut la vignette.</summary>
    public int ImageCount => Math.Max(Gallery.Count, 1);

    public IReadOnlyList<string> PartnersOf(PartnerRole role) => role switch
    {
        PartnerRole.Architect => Architects,
        PartnerRole.Owner => Owners,
        _ => Contractors,
    };
}
