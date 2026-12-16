using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using WebsiteContentManager.Application.Editing;
using WebsiteContentManager.Desktop.Services;
using WebsiteContentManager.Domain.Affaires;
using WebsiteContentManager.Domain.Catalog;
using WebsiteContentManager.Domain.Matching;

namespace WebsiteContentManager.Desktop.ViewModels;

/// <summary>Ligne de la liste : une affaire et/ou un projet du site.</summary>
public sealed partial class CatalogRowViewModel : ObservableObject
{
    private readonly ImagePreviewLoader previews;
    /// <summary>Adresse de la vignette chargée ou en cours de chargement.</summary>
    private string? requestedThumbnail;
    private Bitmap? thumbnail;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Code), nameof(Title), nameof(Details), nameof(Subtitle), nameof(Year), nameof(Status), nameof(IsHidden),
        nameof(IsOnWebsite), nameof(Rating), nameof(RatingLabel), nameof(IsWithoutAffaire), nameof(IsConception),
        nameof(KindLabel), nameof(Thumbnail), nameof(IsNewProject), nameof(PageLink))]
    private CatalogEntry entry;

    /// <summary>Modifications en cours, pas encore publiées.</summary>
    [ObservableProperty]
    private bool isModified;

    /// <summary>Titre en cours de saisie d'un nouveau projet, pour le reconnaître dans la liste.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title), nameof(Details))]
    private string? draftTitle;

    /// <summary>Rang sur le site (0 = premier), déplacements en cours compris ; null : absent du site.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RankLabel))]
    private int? position;

    public CatalogRowViewModel(CatalogEntry entry, ImagePreviewLoader previews)
    {
        this.entry = entry;
        this.previews = previews;
        SearchKey = BuildSearchKey(entry);
    }

    public string Key => Entry.Key;
    public string? Slug => Entry.Project?.Slug;
    public string Code => Entry.Affaire?.Code.Value ?? string.Empty;
    public string RankLabel => Position is { } rank ? $"{rank + 1}" : string.Empty;

    /// <summary>Titre affiché sur le site, sinon nom de l'affaire.</summary>
    public string Title => Entry.WebTitle ?? (Entry.Affaire is { } affaire ? AffaireName(affaire) : string.IsNullOrWhiteSpace(DraftTitle) ? Entry.DisplayName : DraftTitle);

    /// <summary>Info-bulle : titre complet, et nom de l'affaire quand le titre affiché est celui du site.</summary>
    public string Details => Entry is { Affaire: { } affaire, Project: not null }
        ? $"{Title}\nAffaire {affaire.Code.Value} : {AffaireName(affaire)}"
        : Title;

    public string Subtitle => string.Join("  ·  ", new[]
    {
        Entry.Affaire?.Code.Value ?? "Sans affaire",
        // Déjà dans le titre des affaires qui ne sont pas sur le site.
        IsOnWebsite ? Entry.Affaire?.CityWithoutDistrict : null,
        $"{Year}",
        IsOnWebsite ? null : IsNewProject ? "à publier" : "pas sur le site",
    }.Where(part => !string.IsNullOrEmpty(part)));

    public int Year => Entry.Year;
    public WebStatus Status => Entry.Status;
    public bool IsOnWebsite => Entry.Project is not null;
    public bool IsHidden => Status == WebStatus.Hidden;
    public PresentabilityLevel Rating => Entry.Rating;
    public string RatingLabel => $"Présentation {Rating.Label().ToLowerInvariant()}";
    public PageLink? PageLink => PageLink.For(Entry.Project);
    /// <summary>Projet sans affaire en cours de création, pas encore sur le site.</summary>
    public bool IsNewProject => Entry.IsNewProject;
    public bool IsWithoutAffaire => Entry.IsUnlinkedProject;
    public bool IsConception => Entry.Affaire?.Kind == AffaireKind.Conception;

    /// <summary>Repère de type, affiché à défaut de vignette.</summary>
    public string KindLabel => Entry.Affaire?.Kind switch
    {
        AffaireKind.Execution => "EXE",
        AffaireKind.Conception => "CONC",
        _ => "WEB",
    };

    /// <summary>
    /// Vignette du site. Demandée à la lecture : la liste étant virtualisée,
    /// seules les lignes affichées chargent une image.
    /// </summary>
    public Bitmap? Thumbnail
    {
        get
        {
            if (Entry.Project?.Content.Thumbnail is { } image && image.Url != requestedThumbnail)
            {
                requestedThumbnail = image.Url;
                _ = LoadThumbnailAsync(new DraftImage.Online(image));
            }

            return thumbnail;
        }
    }

    /// <summary>Texte normalisé (sans accents) pour une recherche instantanée.</summary>
    public string SearchKey { get; private set; }

    /// <summary>Mots d'une recherche, à comparer avec <see cref="Contains"/>.</summary>
    public static IReadOnlyList<string> SearchWords(string text) =>
        TextNormalizer.Normalize(text).Split(' ', StringSplitOptions.RemoveEmptyEntries);

    public bool Contains(IReadOnlyList<string> words) => words.All(word => SearchKey.Contains(word, StringComparison.Ordinal));

    partial void OnEntryChanged(CatalogEntry value) => SearchKey = BuildSearchKey(value);

    private async Task LoadThumbnailAsync(DraftImage image)
    {
        thumbnail = await previews.LoadAsync(image);
        OnPropertyChanged(nameof(Thumbnail));
    }

    private static string AffaireName(Affaire affaire) =>
        $"{affaire.Name} {affaire.CityWithoutDistrict.ToUpperInvariant()}".Trim();

    private static string BuildSearchKey(CatalogEntry entry) => TextNormalizer.Normalize(string.Join(' ',
        entry.Affaire?.Code.Value,
        entry.Affaire?.Name,
        entry.Affaire?.City,
        entry.WebTitle,
        entry.Year));
}
