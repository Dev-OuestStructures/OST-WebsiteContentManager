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

    /// <summary>Meilleure grande photo disponible.</summary>
    public ImageRef LargestPhoto => Hero ?? Gallery.FirstOrDefault() ?? Thumbnail;

    /// <summary>Toutes les images de la fiche : galerie, vignette et en-tête.</summary>
    public IEnumerable<ImageRef> AllImages => Hero is null ? Gallery.Append(Thumbnail) : Gallery.Append(Thumbnail).Append(Hero);

    public int PartnerCount => Architects.Count + Owners.Count + Contractors.Count;

    /// <summary>Images visibles sur la fiche : la galerie, ou à défaut la vignette.</summary>
    public int ImageCount => Math.Max(Gallery.Count, 1);

    /// <summary>Contenu identique, listes comprises (l'égalité des records compare les listes par référence).</summary>
    public bool HasSameContentAs(ProjectContent other) =>
        this with
        {
            Gallery = other.Gallery,
            Types = other.Types,
            Materials = other.Materials,
            Architects = other.Architects,
            Owners = other.Owners,
            Contractors = other.Contractors,
        } == other
        && Gallery.SequenceEqual(other.Gallery)
        && Types.SequenceEqual(other.Types)
        && Materials.SequenceEqual(other.Materials)
        && Architects.SequenceEqual(other.Architects)
        && Owners.SequenceEqual(other.Owners)
        && Contractors.SequenceEqual(other.Contractors);

    public IReadOnlyList<string> PartnersOf(PartnerRole role) => role switch
    {
        PartnerRole.Architect => Architects,
        PartnerRole.Owner => Owners,
        _ => Contractors,
    };
}
