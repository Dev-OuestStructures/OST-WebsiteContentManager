using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using WebsiteContentManager.Application.Editing;
using WebsiteContentManager.Domain.Affaires;
using WebsiteContentManager.Domain.Catalog;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Desktop.ViewModels;

/// <summary>
/// Fiche d'une affaire / d'un projet : tout le contenu du site modifiable au
/// même endroit, avec la note de présentation recalculée en direct.
/// </summary>
/// <remarks>
/// La classe est répartie en fichiers, un par sujet :
/// <list type="bullet">
/// <item>ici : en-tête, contenu saisi, suivi des modifications et de la qualité ;</item>
/// <item><c>.Images</c> : galerie, image principale et photos du NAS ;</item>
/// <item><c>.InputHelpers</c> : propositions de saisie, localisation, liens ;</item>
/// <item><c>.Publishing</c> : enregistrement sur le site et annulation ;</item>
/// <item><c>.WebsiteChanges</c> : changements faits sur le site pendant la saisie.</item>
/// </list>
/// </remarks>
public sealed partial class ProjectEditorViewModel : ObservableObject, IImageTileHost, IReorderHost
{
    private readonly EditorServices services;
    private IReadOnlyList<Category> typeCategories;
    private IReadOnlyList<Category> materialCategories;
    /// <summary>Contenu du site, auquel la saisie est comparée.</summary>
    private ProjectDraft initialDraft = null!;
    /// <summary>Vrai pendant que la fiche se remplit : ce ne sont pas des saisies.</summary>
    private bool isLoadingDraft;

    public ProjectEditorViewModel(
        CatalogEntry entry,
        IReadOnlyList<Category> typeCategories,
        IReadOnlyList<Category> materialCategories,
        EditorServices services)
    {
        this.services = services;
        this.typeCategories = typeCategories;
        this.materialCategories = materialCategories;
        this.entry = entry;
        LoadDraft(DraftFactory.Create(entry));
    }

    /// <summary>Projet enregistré sur le site (création ou mise à jour) ; transmet la ligne d'avant, sa clé a pu changer.</summary>
    public event EventHandler<CatalogEntry>? PublishedToWebsite;

    /// <summary>Fiche d'un projet qui n'existe plus, ou création abandonnée : à fermer.</summary>
    public event EventHandler? Abandoned;

    // ----- En-tête -----

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Heading), nameof(AffaireCode), nameof(HasAffaire), nameof(IsOnWebsite),
        nameof(PageLink), nameof(PublishLabel), nameof(WebsiteStateLabel), nameof(Status), nameof(KindLabel),
        nameof(Subtitle), nameof(HeaderTitle), nameof(HasCover), nameof(IsNewProject), nameof(ResetLabel), nameof(ResetDetails))]
    [NotifyCanExecuteChangedFor(nameof(ResetCommand))]
    private CatalogEntry entry;

    public string Heading => Entry.DisplayName;
    public string? AffaireCode => Entry.Affaire?.Code.Value;
    public bool HasAffaire => Entry.Affaire is not null;
    public bool IsOnWebsite => Entry.Project is not null;
    /// <summary>Projet sans affaire en cours de création.</summary>
    public bool IsNewProject => Entry.IsNewProject;
    public PageLink? PageLink => PageLink.For(Entry.Project);
    public WebStatus Status => Entry.Status;

    public string KindLabel => Entry.Affaire?.Kind switch
    {
        AffaireKind.Execution => "Exécution",
        AffaireKind.Conception => "Conception",
        _ => IsNewProject ? "Nouveau projet sans affaire" : "Projet du site sans affaire",
    };

    /// <summary>Ligne sous le titre : type, année, ville.</summary>
    public string Subtitle => Entry.Affaire is { } affaire
        ? $"{KindLabel} · {affaire.Year} · {affaire.CityWithoutDistrict}".TrimEnd(' ', '·')
        : KindLabel;

    public string WebsiteStateLabel => Entry.Status switch
    {
        WebStatus.Online => "En ligne",
        WebStatus.Hidden => "Masqué sur le site",
        _ => "Pas encore sur le site",
    };

    // ----- Contenu saisi -----

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HeaderTitle))]
    private string title = string.Empty;

    /// <summary>Titre web en cours de saisie, sinon le nom de l'affaire.</summary>
    public string HeaderTitle => string.IsNullOrWhiteSpace(Title) ? Heading : Title;

    [ObservableProperty]
    private decimal? year;

    [ObservableProperty]
    private bool published;

    [ObservableProperty]
    private bool inProgress;

    [ObservableProperty]
    private string mission = string.Empty;

    [ObservableProperty]
    private string cost = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DescriptionCounter))]
    private string description = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LocationText), nameof(HasLocation))]
    private GeoPoint? location;

    public string DescriptionCounter => $"{Description.Length} / {ProjectLimits.Description}";
    public bool HasLocation => Location is not null;
    public string LocationText => Location is { } point
        ? string.Create(CultureInfo.InvariantCulture, $"{point.Latitude:0.00000}, {point.Longitude:0.00000}")
        : "Non renseignée : le projet n'apparaîtra pas sur la carte.";

    public ObservableCollection<PartnerGroupViewModel> PartnerGroups { get; } = [];
    public ObservableCollection<ChoiceViewModel> TypeChoices { get; } = [];
    public ObservableCollection<ChoiceViewModel> MaterialChoices { get; } = [];

    // ----- Qualité et état -----

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RatingLabel), nameof(RatingPercent))]
    private PresentabilityLevel rating;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMissingItems))]
    private IReadOnlyList<string> missingItems = [];

    public bool HasMissingItems => MissingItems.Count > 0;

    /// <summary>Jauge de la carte « Qualité » : un cinquième par niveau.</summary>
    public int RatingPercent => (int)Rating * 100 / (int)PresentabilityLevel.Excellente;

    public string RatingLabel => DisplayText.RatingLabel(Rating);

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PublishCommand), nameof(ResetCommand))]
    private bool isDirty;

    /// <summary>Rubriques modifiées depuis la version du site.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ChangesLabel), nameof(ChangesDetails))]
    private IReadOnlyList<string> changes = [];

    public string ChangesLabel => Changes.Count switch
    {
        0 => "Aucune modification",
        1 => "1 modification",
        var count => $"{count} modifications",
    };

    public string? ChangesDetails => Changes.Count == 0 ? null : string.Join(", ", Changes);

    /// <summary>Contenu actuel de la fiche, tel qu'il serait publié.</summary>
    public ProjectDraft BuildDraft() => new()
    {
        Title = Title,
        Year = (int)(Year ?? 0),
        InProgress = InProgress,
        Published = Published,
        Mission = Mission,
        Cost = Cost,
        Description = Description,
        Gallery = Gallery.Select(tile => tile.Image).ToList(),
        Cover = CoverTile?.Image,
        Types = SelectedValues(TypeChoices),
        Materials = SelectedValues(MaterialChoices),
        Partners = PartnerGroups
            .SelectMany(group => group.Items.Select(item => new PartnerChoice(item.Value, group.Role, item.IsSelected, item.FromDatabase)))
            .ToList(),
        Location = Location,
    };

    private static HashSet<string> SelectedValues(IEnumerable<ChoiceViewModel> choices) =>
        choices.Where(choice => choice.IsSelected).Select(choice => choice.Value).ToHashSet();

    /// <summary>Remplit la fiche : rien n'est alors considéré comme modifié.</summary>
    private void LoadDraft(ProjectDraft draft)
    {
        isLoadingDraft = true;
        initialDraft = draft;
        Title = draft.Title;
        Year = draft.Year;
        Published = draft.Published;
        InProgress = draft.InProgress;
        Mission = draft.Mission;
        Cost = draft.Cost;
        Description = draft.Description;
        Location = draft.Location;
        Coordinates = string.Empty;
        LoadGallery(draft.Gallery);
        RebuildChoices(draft);
        Errors = [];
        Conflict = WebsiteConflict.None;
        isLoadingDraft = false;
        Changes = [];
        IsDirty = false;
        UpdateQuality();
        _ = LoadCoverPhotoAsync();
    }

    /// <summary>Cases à cocher des catégories et des partenaires, d'après le brouillon.</summary>
    private void RebuildChoices(ProjectDraft draft)
    {
        Fill(TypeChoices, typeCategories, draft.Types);
        Fill(MaterialChoices, materialCategories, draft.Materials);

        PartnerGroups.Clear();
        foreach (var role in Enum.GetValues<PartnerRole>())
        {
            var items = draft.Partners
                .Where(partner => partner.Role == role)
                .Select(partner => new PartnerItemViewModel(partner.Name, partner.FromDatabase, partner.Selected, OnContentChanged));
            PartnerGroups.Add(new PartnerGroupViewModel(role, items, OnContentChanged));
        }
    }

    private void Fill(ObservableCollection<ChoiceViewModel> choices, IEnumerable<Category> categories, IReadOnlySet<string> selected)
    {
        choices.Clear();
        foreach (var category in categories)
        {
            choices.Add(new ChoiceViewModel(category.Slug, category.Label, null, selected.Contains(category.Slug), OnContentChanged));
        }
    }

    /// <summary>Une saisie : la liste des modifications et la note sont recalculées.</summary>
    private void OnContentChanged()
    {
        if (isLoadingDraft)
        {
            return;
        }

        SuccessMessage = null;
        UpdateChanges();
        UpdateQuality();
    }

    /// <summary>Une saisie ramenée au contenu du site n'est plus une modification.</summary>
    private void UpdateChanges()
    {
        Changes = BuildDraft().ChangesFrom(initialDraft);
        IsDirty = Changes.Count > 0 || HasConflict;
    }

    private void UpdateQuality()
    {
        var facts = BuildDraft().Facts(hasCurrentCover: IsOnWebsite);
        Rating = Presentability.Evaluate(facts);
        MissingItems = Presentability.MissingItems(facts);
    }

    partial void OnTitleChanged(string value) => OnContentChanged();
    partial void OnYearChanged(decimal? value) => OnContentChanged();
    partial void OnPublishedChanged(bool value) => OnContentChanged();
    partial void OnInProgressChanged(bool value) => OnContentChanged();
    partial void OnMissionChanged(string value) => OnContentChanged();
    partial void OnCostChanged(string value) => OnContentChanged();
    partial void OnDescriptionChanged(string value) => OnContentChanged();
    partial void OnLocationChanged(GeoPoint? value) => OnContentChanged();
}
