using CommunityToolkit.Mvvm.ComponentModel;
using WebsiteContentManager.Domain.Affaires;
using WebsiteContentManager.Domain.Catalog;
using WebsiteContentManager.Domain.Matching;

namespace WebsiteContentManager.Desktop.ViewModels;

/// <summary>Ligne du tableau : une affaire et/ou un projet du site.</summary>
public sealed partial class CatalogRowViewModel : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Code), nameof(Name), nameof(WebTitle), nameof(Year), nameof(Status),
        nameof(StatusLabel), nameof(StatusOrder), nameof(Rating), nameof(RatingLabel), nameof(IsWithoutAffaire),
        nameof(IsConception), nameof(KindLabel))]
    private CatalogEntry entry;

    /// <summary>Modifications en cours, pas encore publiées.</summary>
    [ObservableProperty]
    private bool isModified;

    public CatalogRowViewModel(CatalogEntry entry)
    {
        this.entry = entry;
        SearchKey = BuildSearchKey(entry);
    }

    public string Key => Entry.Key;
    public string Code => Entry.Affaire?.Code.Value ?? "—";
    public string Name => Entry.Affaire is { } affaire
        ? $"{affaire.Name} · {affaire.CityWithoutDistrict.ToUpperInvariant()}".TrimEnd(' ', '·')
        : Entry.Project!.Content.Title;
    public string WebTitle => Entry.WebTitle ?? "—";
    public int Year => Entry.Year;
    public WebStatus Status => Entry.Status;
    /// <summary>Tri par défaut : en ligne, masqués, puis absents du site.</summary>
    public int StatusOrder => Status switch { WebStatus.Online => 0, WebStatus.Hidden => 1, _ => 2 };
    public string StatusLabel => Status switch
    {
        WebStatus.Online => "En ligne",
        WebStatus.Hidden => "Masqué",
        _ => "Absent",
    };
    public PresentabilityLevel Rating => Entry.Rating;
    public string RatingLabel => Rating.Label();
    public bool IsWithoutAffaire => Entry.IsUnlinkedProject;
    public bool IsConception => Entry.Affaire?.Kind == AffaireKind.Conception;

    /// <summary>Pastille de type : exécution, conception, ou projet du site seul.</summary>
    public string KindLabel => Entry.Affaire?.Kind switch
    {
        AffaireKind.Execution => "EXE",
        AffaireKind.Conception => "CONC",
        _ => "WEB",
    };

    /// <summary>Texte normalisé (sans accents) pour une recherche instantanée.</summary>
    public string SearchKey { get; private set; }

    partial void OnEntryChanged(CatalogEntry value) => SearchKey = BuildSearchKey(value);

    private static string BuildSearchKey(CatalogEntry entry) => TextNormalizer.Normalize(string.Join(' ',
        entry.Affaire?.Code.Value,
        entry.Affaire?.Name,
        entry.Affaire?.City,
        entry.WebTitle,
        entry.Year));
}
