using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WebsiteContentManager.Application.Abstractions;
using WebsiteContentManager.Application.Editing;
using WebsiteContentManager.Desktop.Services;
using WebsiteContentManager.Domain.Affaires;
using WebsiteContentManager.Domain.Catalog;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Desktop.ViewModels;

/// <summary>Dépendances communes à tous les éditeurs (regroupées pour garder un constructeur lisible).</summary>
public sealed record EditorServices(
    ProjectPublisher Publisher,
    IPhotoLibrary Photos,
    ImagePreviewLoader Previews,
    IUserInteraction UserInteraction);

/// <summary>Ce qui est arrivé sur le site à une fiche en cours de modification.</summary>
public enum WebsiteConflict
{
    None,
    /// <summary>Contenu modifié par quelqu'un d'autre.</summary>
    Modified,
    /// <summary>Projet supprimé du site.</summary>
    Removed,
}

/// <summary>
/// Fiche d'une affaire / d'un projet : tout le contenu du site modifiable
/// au même endroit, avec la note de présentation recalculée en direct.
/// </summary>
public sealed partial class ProjectEditorViewModel : ObservableObject, IImageTileHost, IReorderHost
{
    private readonly EditorServices services;
    private IReadOnlyList<Category> typeCategories;
    private IReadOnlyList<Category> materialCategories;
    private ProjectDraft initialDraft = null!;
    private bool isLoadingDraft;
    /// <summary>Fichier d'origine des photos envoyées depuis cette fiche, par référence sur le site.</summary>
    private readonly Dictionary<string, string> uploadedFrom = [];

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

    #region En-tête

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Heading), nameof(AffaireCode), nameof(HasAffaire), nameof(IsOnWebsite),
        nameof(PageLink), nameof(PublishLabel), nameof(WebsiteStateLabel), nameof(Status), nameof(KindLabel), nameof(Subtitle), nameof(HeaderTitle), nameof(HasCover),
        nameof(IsNewProject), nameof(ResetLabel), nameof(ResetDetails))]
    [NotifyCanExecuteChangedFor(nameof(ResetCommand))]
    private CatalogEntry entry;

    public string Heading => Entry.DisplayName;
    public string? AffaireCode => Entry.Affaire?.Code.Value;
    public bool HasAffaire => Entry.Affaire is not null;
    public bool IsOnWebsite => Entry.Project is not null;
    /// <summary>Projet sans affaire en cours de création.</summary>
    public bool IsNewProject => Entry.IsNewProject;
    public PageLink? PageLink => PageLink.For(Entry.Project);
    public string PublishLabel => IsOnWebsite ? "Enregistrer sur le site" : "Publier sur le site";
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

    #endregion

    #region Contenu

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

    public ObservableCollection<ImageTileViewModel> Gallery { get; } = [];
    public ObservableCollection<PartnerGroupViewModel> PartnerGroups { get; } = [];
    public ObservableCollection<ChoiceViewModel> TypeChoices { get; } = [];
    public ObservableCollection<ChoiceViewModel> MaterialChoices { get; } = [];

    /// <summary>Nouvelle image principale ; null : celle déjà en ligne est conservée.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNewCover), nameof(HasCover))]
    private ImageTileViewModel? coverTile;

    /// <summary>Image principale, en grand en tête de la fiche.</summary>
    [ObservableProperty]
    private Bitmap? coverPhoto;

    /// <summary>Image affichée (ou en cours de chargement) en tête de la fiche.</summary>
    private DraftImage? shownCover;

    public bool HasNewCover => CoverTile is not null;
    public bool HasCover => HasNewCover || IsOnWebsite;

    #endregion

    #region Qualité et état

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RatingLabel), nameof(RatingPercent))]
    private PresentabilityLevel rating;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMissingItems))]
    private IReadOnlyList<string> missingItems = [];

    public bool HasMissingItems => MissingItems.Count > 0;

    /// <summary>Jauge de la carte « Qualité » : un cinquième par niveau.</summary>
    public int RatingPercent => (int)Rating * 100 / (int)PresentabilityLevel.Excellente;

    public string RatingLabel => $"Présentation {Rating.Label().ToLowerInvariant()}";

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

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasErrors))]
    private IReadOnlyList<string> errors = [];

    public bool HasErrors => Errors.Count > 0;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PublishCommand), nameof(ResetCommand))]
    private bool isPublishing;

    [ObservableProperty]
    private string publishStep = string.Empty;

    [ObservableProperty]
    private int publishPercent;

    [ObservableProperty]
    private string? successMessage;

    #endregion

    #region Photos du NAS

    public ObservableCollection<ImageTileViewModel> NasPhotos { get; } = [];

    [ObservableProperty]
    private bool isNasLoading;

    [ObservableProperty]
    private string? nasMessage;

    #endregion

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
        Types = TypeChoices.Where(c => c.IsSelected).Select(c => c.Value).ToHashSet(),
        Materials = MaterialChoices.Where(c => c.IsSelected).Select(c => c.Value).ToHashSet(),
        Partners = PartnerGroups
            .SelectMany(group => group.Items.Select(item => new PartnerChoice(item.Value, group.Role, item.IsSelected, item.FromDatabase)))
            .ToList(),
        Location = Location,
    };

    #region Chargement et suivi des modifications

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

        Gallery.Clear();
        foreach (var image in draft.Gallery)
        {
            Gallery.Add(CreateTile(image));
        }

        CoverTile = null;
        RefreshNasMarks();
        RebuildChoices(draft);
        Errors = [];
        Conflict = WebsiteConflict.None;
        isLoadingDraft = false;
        Changes = [];
        IsDirty = false;
        UpdateQuality();
        _ = LoadCoverPhotoAsync();
    }

    private void RebuildChoices(ProjectDraft draft)
    {
        TypeChoices.Clear();
        foreach (var category in typeCategories)
        {
            TypeChoices.Add(new ChoiceViewModel(category.Slug, category.Label, null, draft.Types.Contains(category.Slug), OnContentChanged));
        }

        MaterialChoices.Clear();
        foreach (var category in materialCategories)
        {
            MaterialChoices.Add(new ChoiceViewModel(category.Slug, category.Label, null, draft.Materials.Contains(category.Slug), OnContentChanged));
        }

        PartnerGroups.Clear();
        foreach (var role in Enum.GetValues<PartnerRole>())
        {
            var items = draft.Partners
                .Where(partner => partner.Role == role)
                .Select(partner => new PartnerItemViewModel(partner.Name, partner.FromDatabase, partner.Selected, OnContentChanged));
            PartnerGroups.Add(new PartnerGroupViewModel(role, items, OnContentChanged));
        }
    }

    private async Task LoadCoverPhotoAsync()
    {
        var current = Entry.Project is { Content: var content } ? new DraftImage.Online(content.Hero ?? content.Thumbnail) : null;
        var cover = CoverTile?.Image ?? current;
        if (cover == shownCover)
        {
            return;
        }

        shownCover = cover;
        CoverPhoto = CoverTile?.Preview;
        var photo = cover is null ? null : await services.Previews.LoadLargeAsync(cover);
        if (cover == shownCover)
        {
            CoverPhoto = photo;
        }
    }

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

    partial void OnCoverTileChanged(ImageTileViewModel? value)
    {
        if (!isLoadingDraft)
        {
            _ = LoadCoverPhotoAsync();
        }
    }

    #endregion

    #region Publication

    /// <summary>Jamais avant d'avoir choisi entre sa version et celle du site.</summary>
    private bool CanPublish() => IsDirty && !IsPublishing && !HasConflict;

    [RelayCommand(CanExecute = nameof(CanPublish))]
    private async Task PublishAsync()
    {
        var draft = BuildDraft();
        Errors = DraftValidator.Validate(draft, hasCurrentCover: IsOnWebsite);
        if (HasErrors)
        {
            return;
        }

        IsPublishing = true;
        var progress = new Progress<PublishProgress>(step =>
        {
            PublishStep = step.Step;
            PublishPercent = step.Percent;
        });
        try
        {
            var project = await services.Publisher.PublishAsync(Entry, draft, progress, CancellationToken.None);
            RememberUploads(draft.Gallery, project.Content.Gallery);
            var previous = Entry;
            Entry = Entry.WithProject(project);
            LoadDraft(DraftFactory.Create(Entry));
            SuccessMessage = project.Content.Published ? "Publié : la fiche est en ligne." : "Enregistré : le projet est masqué sur le site.";
            PublishedToWebsite?.Invoke(this, previous);
        }
        catch (DraftInvalidException invalid)
        {
            Errors = invalid.Errors;
        }
        catch (Exception exception)
        {
            Errors = [$"Le site n'a pas enregistré la fiche : {exception.Message}"];
        }
        finally
        {
            IsPublishing = false;
        }
    }

    /// <summary>La galerie enregistrée garde l'ordre du brouillon.</summary>
    private void RememberUploads(IReadOnlyList<DraftImage> sent, IReadOnlyList<ImageRef> saved)
    {
        foreach (var (image, reference) in sent.Zip(saved))
        {
            if (image is DraftImage.Local local)
            {
                uploadedFrom[reference.Ref] = local.Path;
            }
        }
    }

    private bool CanReset() => (IsDirty || IsNewProject) && !IsPublishing;

    public string ResetLabel => IsNewProject ? "Abandonner" : "Annuler";
    public string ResetDetails => IsNewProject ? "Ne pas créer ce projet" : "Revenir au contenu du site";

    /// <summary>Revient au contenu du site, éventuellement modifié entre-temps ; abandonne un projet en cours de création.</summary>
    [RelayCommand(CanExecute = nameof(CanReset))]
    private void Reset()
    {
        if (IsGone || IsNewProject)
        {
            IsDirty = false;
            Abandoned?.Invoke(this, EventArgs.Empty);
            return;
        }

        LoadDraft(initialDraft);
    }

    #endregion

    #region Changements venus du site

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasConflict), nameof(ConflictMessage), nameof(IsGone), nameof(AcceptWebsiteLabel))]
    [NotifyCanExecuteChangedFor(nameof(PublishCommand), nameof(KeepMineCommand))]
    private WebsiteConflict conflict;

    public bool HasConflict => Conflict != WebsiteConflict.None;

    /// <summary>Projet supprimé, sans affaire pour le recréer : la fiche ne peut plus être enregistrée.</summary>
    public bool IsGone => Conflict == WebsiteConflict.Removed && Entry.Project is not null;

    public string AcceptWebsiteLabel => IsGone ? "Fermer la fiche" : "Prendre la version du site";

    public string? ConflictMessage => Conflict switch
    {
        WebsiteConflict.Modified => "Cette fiche a été modifiée sur le site pendant que vous la modifiiez. Choisissez la version à garder avant d'enregistrer.",
        WebsiteConflict.Removed when IsGone => "Ce projet a été supprimé du site : vos modifications ne peuvent plus être enregistrées.",
        WebsiteConflict.Removed => "Ce projet a été supprimé du site pendant que vous le modifiiez. Vous pouvez garder vos textes pour le publier à nouveau.",
        _ => null,
    };

    /// <summary>
    /// Données relues sur le site. Sans modification en cours, la fiche les
    /// affiche ; sinon, rien n'est remplacé sans l'accord de l'utilisateur.
    /// </summary>
    /// <param name="fresh">null : le projet n'est plus sur le site.</param>
    public void UpdateFromWebsite(CatalogEntry? fresh, IReadOnlyList<Category> types, IReadOnlyList<Category> materials)
    {
        if (IsPublishing)
        {
            // La réponse à l'enregistrement en cours apportera le contenu à jour.
            return;
        }

        if (fresh is null)
        {
            Conflict = WebsiteConflict.Removed;
            return;
        }

        var wasOnWebsite = IsOnWebsite;
        var hasSameContent = Entry.Project is { } before && fresh.Project is { } after
            ? before.Content.HasSameContentAs(after.Content)
            : wasOnWebsite == (fresh.Project is not null);
        var hasSameAffaire = ReferenceEquals(Entry.Affaire, fresh.Affaire);
        var hasSameCategories = typeCategories.SequenceEqual(types) && materialCategories.SequenceEqual(materials);
        typeCategories = types;
        materialCategories = materials;
        Entry = fresh;
        if (hasSameContent && hasSameAffaire && hasSameCategories)
        {
            return;
        }

        var websiteDraft = DraftFactory.Create(fresh);
        if (!IsDirty)
        {
            LoadDraft(websiteDraft);
            return;
        }

        initialDraft = websiteDraft;
        if (!hasSameCategories)
        {
            isLoadingDraft = true;
            RebuildChoices(BuildDraft());
            isLoadingDraft = false;
        }

        if (!hasSameContent)
        {
            Conflict = wasOnWebsite && !IsOnWebsite ? WebsiteConflict.Removed : WebsiteConflict.Modified;
            UpdateQuality();
            _ = LoadCoverPhotoAsync();
        }

        UpdateChanges();
    }

    private bool CanKeepMine() => HasConflict && !IsGone;

    /// <summary>Garde la saisie : le prochain enregistrement remplacera la version du site.</summary>
    [RelayCommand(CanExecute = nameof(CanKeepMine))]
    private void KeepMine()
    {
        // Photos retirées du site entre-temps : leurs fichiers ont pu y être supprimés.
        var online = Entry.Project is { } project
            ? project.Content.Gallery.Append(project.Content.Thumbnail).Append(project.Content.Hero).Select(image => image?.Ref).ToHashSet()
            : [];
        foreach (var tile in Gallery.Where(tile => tile.Image is DraftImage.Online { Image.Ref: var reference } && !online.Contains(reference)).ToList())
        {
            Remove(tile);
        }

        Conflict = WebsiteConflict.None;
        UpdateChanges();
    }

    #endregion

    #region Aides à la saisie

    [RelayCommand]
    private void SuggestTitle()
    {
        if (Entry.Affaire is { } affaire)
        {
            Title = affaire.SuggestedWebTitle;
        }
    }

    [RelayCommand]
    private void UseDefaultMission()
    {
        if (Entry.Affaire is { } affaire)
        {
            Mission = affaire.DefaultMission;
        }
    }

    [RelayCommand]
    private void UseDatabaseCost()
    {
        if (Entry.Affaire is { Cost: > 0 } affaire)
        {
            Cost = CostFormatter.Format(affaire.Cost);
        }
    }

    [RelayCommand]
    private void UseAffaireLocation() => Location = Entry.Affaire?.Location;

    /// <summary>Coordonnées collées depuis une carte : « 48.1173, -1.6778 ».</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasInvalidCoordinates))]
    [NotifyCanExecuteChangedFor(nameof(UseCoordinatesCommand))]
    private string coordinates = string.Empty;

    public bool HasInvalidCoordinates => !string.IsNullOrWhiteSpace(Coordinates) && !CanUseCoordinates();

    private bool CanUseCoordinates() => GeoPoint.TryParse(Coordinates) is not null;

    [RelayCommand(CanExecute = nameof(CanUseCoordinates))]
    private void UseCoordinates()
    {
        Location = GeoPoint.TryParse(Coordinates);
        Coordinates = string.Empty;
    }

    [RelayCommand]
    private void ClearLocation() => Location = null;

    [RelayCommand]
    private void ShowOnMap()
    {
        if (Location is { } point)
        {
            services.UserInteraction.OpenUrl(string.Create(
                CultureInfo.InvariantCulture,
                $"https://www.openstreetmap.org/?mlat={point.Latitude}&mlon={point.Longitude}#map=17/{point.Latitude}/{point.Longitude}"));
        }
    }

    [RelayCommand]
    private void OpenOnWebsite()
    {
        if (PageLink is { } link)
        {
            services.UserInteraction.OpenUrl(link.Url);
        }
    }

    #endregion

    #region Images

    [RelayCommand]
    private async Task AddFilesAsync()
    {
        var folder = Entry.Affaire is { } affaire ? services.Photos.FindPhotoFolder(affaire) : null;
        AddLocalImages(await services.UserInteraction.PickImagesAsync(folder));
    }

    /// <summary>Photos choisies ou glissées depuis l'Explorateur.</summary>
    public void AddLocalImages(IEnumerable<string> paths)
    {
        var known = GallerySources();
        foreach (var path in paths.Where(p => ImageFiles.IsImage(p) && known.Add(p)))
        {
            AddTileToGallery(CreateTile(new DraftImage.Local(path)));
        }

        RefreshNasMarks();
    }

    [RelayCommand]
    private async Task LoadNasPhotosAsync()
    {
        if (Entry.Affaire is not { } affaire || IsNasLoading)
        {
            return;
        }

        IsNasLoading = true;
        NasMessage = null;
        NasPhotos.Clear();
        try
        {
            var photos = await services.Photos.FindPhotosAsync(affaire, CancellationToken.None);
            foreach (var photo in photos)
            {
                var caption = string.IsNullOrEmpty(photo.Folder) ? Path.GetFileName(photo.Path) : $"{photo.Folder} · {Path.GetFileName(photo.Path)}";
                NasPhotos.Add(CreateTile(new DraftImage.Local(photo.Path), caption));
            }

            NasMessage = photos.Count == 0
                ? "Aucune photo trouvée dans le dossier de l'affaire sur le NAS."
                : $"{photos.Count} photo(s) dans le dossier de l'affaire. Cliquez sur « Ajouter » pour les mettre dans la galerie.";
            RefreshNasMarks();
        }
        catch (Exception exception)
        {
            NasMessage = $"NAS inaccessible : {exception.Message}";
        }
        finally
        {
            IsNasLoading = false;
        }
    }

    [RelayCommand]
    private void OpenNasFolder()
    {
        if (Entry.Affaire is { } affaire && services.Photos.FindPhotoFolder(affaire) is { } folder)
        {
            services.UserInteraction.OpenFolder(folder);
        }
    }

    public void SetCover(ImageTileViewModel tile)
    {
        var galleryTile = Gallery.FirstOrDefault(t => SourceOf(t) == SourceOf(tile));
        if (galleryTile is null)
        {
            galleryTile = CreateTile(tile.Image);
            Gallery.Insert(0, galleryTile);
        }

        if (CoverTile is not null)
        {
            CoverTile.IsCover = false;
        }

        galleryTile.IsCover = true;
        CoverTile = galleryTile;
        RefreshNasMarks();
        OnContentChanged();
    }

    public void Remove(ImageTileViewModel tile)
    {
        Gallery.Remove(tile);
        if (CoverTile == tile)
        {
            CoverTile = null;
        }

        RefreshNasMarks();
        OnContentChanged();
    }

    public void Move(ImageTileViewModel tile, int offset) => MoveTo(tile, Gallery.IndexOf(tile) + offset);

    private void MoveTo(ImageTileViewModel tile, int target)
    {
        var index = Gallery.IndexOf(tile);
        if (index >= 0 && target >= 0 && target < Gallery.Count && target != index)
        {
            Gallery.Move(index, target);
            OnContentChanged();
        }
    }

    bool IReorderHost.CanDrag(object item) => !IsPublishing;

    bool IReorderHost.CanDrop(object item, object target) => true;

    void IReorderHost.Reorder(object item, object target, bool after)
    {
        if (item is ImageTileViewModel tile && target is ImageTileViewModel targetTile)
        {
            var from = Gallery.IndexOf(tile);
            var to = Gallery.IndexOf(targetTile);
            // Le retrait de la photo décale d'un rang celles qui la suivaient.
            MoveTo(tile, to + (after ? 1 : 0) - (from < to ? 1 : 0));
        }
    }

    public void AddToGallery(ImageTileViewModel tile) => AddLocalImages([tile.Image.Source]);

    private void AddTileToGallery(ImageTileViewModel tile)
    {
        Gallery.Add(tile);
        // Première image d'un nouveau projet : elle devient l'image principale.
        if (CoverTile is null && !IsOnWebsite)
        {
            SetCover(tile);
        }

        OnContentChanged();
    }

    private void RefreshNasMarks()
    {
        var inGallery = GallerySources();
        foreach (var photo in NasPhotos)
        {
            photo.IsInGallery = inGallery.Contains(photo.Image.Source);
        }
    }

    private HashSet<string> GallerySources() => Gallery.Select(SourceOf).ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>Une photo envoyée depuis cette fiche reste reconnue par son fichier d'origine.</summary>
    private string SourceOf(ImageTileViewModel tile) =>
        tile.Image is DraftImage.Online online && uploadedFrom.TryGetValue(online.Image.Ref, out var path) ? path : tile.Image.Source;

    private ImageTileViewModel CreateTile(DraftImage image, string? caption = null)
    {
        var tile = new ImageTileViewModel(image, caption ?? Path.GetFileName(image.Source), this);
        _ = tile.LoadPreviewAsync(services.Previews);
        return tile;
    }

    #endregion
}
