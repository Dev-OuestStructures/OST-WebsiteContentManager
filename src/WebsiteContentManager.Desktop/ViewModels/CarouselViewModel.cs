using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WebsiteContentManager.Application.Abstractions;
using WebsiteContentManager.Application.Editing;
using WebsiteContentManager.Application.Home;
using WebsiteContentManager.Desktop.Services;
using WebsiteContentManager.Domain.Catalog;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Desktop.ViewModels;

/// <summary>
/// Diaporama de la page d'accueil : projets à la une, leur ordre, leur titre et
/// leur photo. Comme pour une fiche, rien n'est en ligne avant l'enregistrement.
/// </summary>
public sealed partial class CarouselViewModel : ObservableObject, IReorderHost
{
    private readonly IHomeCarouselGateway website;
    private readonly CarouselPublisher publisher;
    private readonly ImagePreviewLoader previews;
    private readonly IPhotoLibrary photos;
    private readonly IUserInteraction userInteraction;
    /// <summary>Une lecture ou un enregistrement à la fois : l'annonce d'un enregistrement en cours attend sa réponse.</summary>
    private readonly SemaphoreSlim access = new(1, 1);
    /// <summary>Photos vues dans le diaporama du site : retirées depuis, elles ne sont plus utilisables.</summary>
    private readonly HashSet<ImageRef> knownImages = [];
    /// <summary>Projets du site par adresse ; null : pas encore lus.</summary>
    private Dictionary<string, CatalogEntry>? projects;
    /// <summary>Dernier diaporama lu sur le site.</summary>
    private HomeCarousel? site;
    private bool isLoadingDraft;

    public CarouselViewModel(
        IHomeCarouselGateway website,
        CarouselPublisher publisher,
        CatalogViewModel catalog,
        ImagePreviewLoader previews,
        IPhotoLibrary photos,
        IUserInteraction userInteraction)
    {
        this.website = website;
        this.publisher = publisher;
        this.previews = previews;
        this.photos = photos;
        this.userInteraction = userInteraction;
        Picker = new RowPickerViewModel(() => Proposals(catalog), row => Add(row.Entry))
        {
            Title = "Ajouter au diaporama",
            Description = "Projets en ligne qui ne sont pas encore à la une",
            EmptyText = "Aucun projet en ligne ne correspond. Seuls les projets visibles sur le site, et pas encore dans le diaporama, sont proposés.",
        };
    }

    /// <summary>Projets en ligne qui ne sont pas déjà à la une.</summary>
    public RowPickerViewModel Picker { get; }

    public ObservableCollection<SlideViewModel> Slides { get; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RemoveCommand), nameof(MoveUpCommand), nameof(MoveDownCommand), nameof(BrowsePhotoCommand))]
    private SlideViewModel? selectedSlide;

    /// <summary>Diaporama affiché sur l'accueil.</summary>
    [ObservableProperty]
    private bool isVisible;

    public bool IsAvailable => site is not null;

    /// <summary>Raison pour laquelle le diaporama n'a pas pu être lu.</summary>
    [ObservableProperty]
    private string? unavailableReason;

    public bool CanAdd => site is not null && Slides.Count < site.MaxSlides && !IsSaving;
    public string CountLabel => site is null ? string.Empty : $"{Slides.Count} sur {site.MaxSlides} au maximum";
    public bool IsEmpty => IsAvailable && Slides.Count == 0;

    #region État

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsModified), nameof(ChangesLabel), nameof(ChangesDetails))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(ResetCommand))]
    private IReadOnlyList<string> changes = [];

    public bool IsModified => Changes.Count > 0 || HasConflict;
    public string ChangesLabel => IsModified ? "Diaporama modifié" : "Aucune modification";
    public string? ChangesDetails => Changes.Count == 0 ? null : string.Join(", ", Changes);

    /// <summary>Le diaporama a changé sur le site pendant la préparation : version à choisir.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsModified), nameof(ChangesLabel))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(ResetCommand), nameof(KeepMineCommand))]
    private bool hasConflict;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanAdd))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(ResetCommand), nameof(RemoveCommand), nameof(MoveUpCommand), nameof(MoveDownCommand))]
    private bool isSaving;

    [ObservableProperty]
    private string saveStep = string.Empty;

    [ObservableProperty]
    private int savePercent;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasErrors))]
    private IReadOnlyList<string> errors = [];

    public bool HasErrors => Errors.Count > 0;

    [ObservableProperty]
    private string? successMessage;

    #endregion

    #region Lecture et changements venus du site

    /// <summary>Lit le diaporama ; un échec est affiché dans la rubrique, sans gêner le reste.</summary>
    [RelayCommand]
    private async Task LoadAsync()
    {
        try
        {
            await RefreshAsync(version: null, CancellationToken.None);
        }
        catch (Exception exception)
        {
            UnavailableReason = exception.Message;
        }
    }

    /// <summary>Relit le diaporama, sauf si <paramref name="version"/> est celle déjà lue.</summary>
    public async Task RefreshAsync(string? version, CancellationToken cancellationToken)
    {
        await access.WaitAsync(cancellationToken);
        try
        {
            if (site is null || version != site.Version)
            {
                Apply(await website.GetCarouselAsync(cancellationToken));
            }
        }
        finally
        {
            access.Release();
        }
    }

    /// <summary>Projets du site : la liste indique à quelle affaire mène chaque diapositive.</summary>
    public void SetProjects(IEnumerable<CatalogEntry> entries)
    {
        projects = new Dictionary<string, CatalogEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries.Where(entry => entry.Project is not null))
        {
            projects.TryAdd(PathKey(entry.Project!.Path), entry);
        }

        foreach (var slide in Slides)
        {
            LinkToProject(slide);
        }
    }

    private void Apply(HomeCarousel fresh)
    {
        UnavailableReason = null;
        if (site?.Version == fresh.Version)
        {
            return;
        }

        SuccessMessage = null;
        var isFirstRead = site is null;
        site = fresh;
        knownImages.UnionWith(fresh.Slides.Select(slide => slide.Image));
        var online = CarouselDraft.From(fresh);
        if (isFirstRead || !IsModified || BuildDraft().ChangesFrom(online).Count == 0)
        {
            Show(online);
        }
        else
        {
            Errors = [];
            HasConflict = true;
            UpdateChanges();
        }

        NotifyAvailability();
    }

    /// <summary>Affiche ce diaporama, sans modification en cours ; les diapositives déjà affichées sont gardées.</summary>
    private void Show(CarouselDraft draft)
    {
        isLoadingDraft = true;
        var selected = SelectedSlide;
        var selectedIndex = selected is null ? 0 : Slides.IndexOf(selected);
        var known = Slides.ToList();
        var shown = new List<SlideViewModel>();
        foreach (var slide in draft.Slides)
        {
            var existing = known.FirstOrDefault(candidate => candidate.Path == slide.Path);
            if (existing is null)
            {
                shown.Add(CreateSlide(slide, isOnWebsite: true));
                continue;
            }

            known.Remove(existing);
            existing.Load(slide);
            shown.Add(existing);
        }

        IsVisible = draft.IsVisible;
        if (!shown.SequenceEqual(Slides))
        {
            Slides.Clear();
            shown.ForEach(Slides.Add);
        }

        SelectedSlide = selected is not null && Slides.Contains(selected)
            ? selected
            : Slides.ElementAtOrDefault(Math.Clamp(selectedIndex, 0, Math.Max(0, Slides.Count - 1)));
        isLoadingDraft = false;
        HasConflict = false;
        Errors = [];
        UpdateChanges();
    }

    private bool CanKeepMine() => HasConflict;

    /// <summary>Garde la préparation : le prochain enregistrement remplacera la version du site.</summary>
    [RelayCommand(CanExecute = nameof(CanKeepMine))]
    private void KeepMine()
    {
        var online = site!.Slides.ToLookup(slide => slide.Path, slide => slide.Image);
        var usable = site.Slides.Select(slide => slide.Image).ToHashSet();
        foreach (var slide in Slides.ToList())
        {
            var isGone = slide.Image is DraftImage.Online { Image: var image } && knownImages.Contains(image) && !usable.Contains(image);
            if (!slide.Rebase(online[slide.Path].FirstOrDefault(), isGone))
            {
                Slides.Remove(slide);
            }
        }

        HasConflict = false;
        OnContentChanged();
    }

    #endregion

    #region Modification

    public CarouselDraft BuildDraft() => new(IsVisible, [.. Slides.Select(slide => slide.ToDraft())]);

    /// <summary>Met un projet à la une, en dernière position.</summary>
    public void Add(CatalogEntry entry)
    {
        if (!CanAdd || entry.Project is not { } project)
        {
            return;
        }

        var slide = CreateSlide(
            new SlideDraft(project.Content.Title, project.Path, new DraftImage.Online(project.Content.LargestPhoto)),
            isOnWebsite: false);
        Slides.Add(slide);
        SelectedSlide = slide;
        OnContentChanged();
    }

    private bool CanEditSlide(SlideViewModel? slide) => (slide ?? SelectedSlide) is not null && !IsSaving;

    /// <summary>Retire une diapositive (celle choisie par défaut) ; le projet reste sur le site.</summary>
    [RelayCommand(CanExecute = nameof(CanEditSlide))]
    private void Remove(SlideViewModel? slide)
    {
        slide ??= SelectedSlide;
        var index = slide is null ? -1 : Slides.IndexOf(slide);
        if (index < 0)
        {
            return;
        }

        var selected = SelectedSlide;
        Slides.RemoveAt(index);
        SelectedSlide = selected != slide ? selected : Slides.ElementAtOrDefault(Math.Min(index, Slides.Count - 1));
        OnContentChanged();
    }

    private bool CanMoveUp() => !IsSaving && SelectedSlide is { } slide && Slides.IndexOf(slide) > 0;

    private bool CanMoveDown() => !IsSaving && SelectedSlide is { } slide && Slides.IndexOf(slide) is var index and >= 0 && index < Slides.Count - 1;

    [RelayCommand(CanExecute = nameof(CanMoveUp))]
    private void MoveUp() => MoveTo(SelectedSlide!, Slides.IndexOf(SelectedSlide!) - 1);

    [RelayCommand(CanExecute = nameof(CanMoveDown))]
    private void MoveDown() => MoveTo(SelectedSlide!, Slides.IndexOf(SelectedSlide!) + 1);

    bool IReorderHost.CanDrag(object item) => !IsSaving;

    bool IReorderHost.CanDrop(object item, object target) => true;

    void IReorderHost.Reorder(object item, object target, bool after)
    {
        if (item is SlideViewModel slide && target is SlideViewModel targetSlide)
        {
            var from = Slides.IndexOf(slide);
            var to = Slides.IndexOf(targetSlide);
            // Le retrait de la diapositive décale d'un rang celles qui la suivaient.
            MoveTo(slide, to + (after ? 1 : 0) - (from < to ? 1 : 0));
        }
    }

    private void MoveTo(SlideViewModel slide, int target)
    {
        var index = Slides.IndexOf(slide);
        if (index < 0 || target < 0 || target >= Slides.Count || target == index)
        {
            return;
        }

        Slides.Move(index, target);
        SelectedSlide = slide;
        OnContentChanged();
    }

    private bool HasSelectedSlide() => SelectedSlide is not null;

    [RelayCommand(CanExecute = nameof(HasSelectedSlide))]
    private async Task BrowsePhotoAsync()
    {
        var slide = SelectedSlide!;
        var folder = slide.Entry?.Affaire is { } affaire ? photos.FindPhotoFolder(affaire) : null;
        UsePhoto(slide, await userInteraction.PickImagesAsync(folder));
    }

    /// <summary>Photo déposée depuis l'Explorateur : remplace celle de la diapositive choisie.</summary>
    public void DropPhotos(IEnumerable<string> paths)
    {
        if (SelectedSlide is { } slide && !IsSaving)
        {
            UsePhoto(slide, paths);
        }
    }

    private static void UsePhoto(SlideViewModel slide, IEnumerable<string> paths)
    {
        if (paths.FirstOrDefault(ImageFiles.IsImage) is { } path)
        {
            slide.UseLocalPhoto(path);
        }
    }

    [RelayCommand]
    private void OpenHomePage()
    {
        if (site is not null)
        {
            userInteraction.OpenUrl(site.PageUrl);
        }
    }

    [RelayCommand]
    private void OpenProjectPage()
    {
        if (SelectedSlide?.PageLink is { } link)
        {
            userInteraction.OpenUrl(link.Url);
        }
    }

    partial void OnIsVisibleChanged(bool value) => OnContentChanged();

    partial void OnSelectedSlideChanged(SlideViewModel? value) => value?.Open();

    #endregion

    #region Enregistrement

    private bool CanSave() => IsModified && !HasConflict && !IsSaving;

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        var draft = BuildDraft();
        Errors = draft.Validate(site!.MaxSlides);
        if (HasErrors)
        {
            return;
        }

        IsSaving = true;
        await access.WaitAsync();
        try
        {
            if (HasConflict)
            {
                // Le site a changé juste avant : à l'utilisateur de choisir.
                return;
            }

            var progress = new Progress<PublishProgress>(step => (SaveStep, SavePercent) = (step.Step, step.Percent));
            var saved = await publisher.PublishAsync(site, draft, progress, CancellationToken.None);
            site = saved;
            knownImages.UnionWith(saved.Slides.Select(slide => slide.Image));
            Show(CarouselDraft.From(saved));
            SuccessMessage = saved.IsVisible ? "Enregistré : l'accueil est à jour." : "Enregistré : le diaporama est masqué sur l'accueil.";
        }
        catch (DraftInvalidException invalid)
        {
            Errors = invalid.Errors;
        }
        catch (Exception exception)
        {
            Errors = [$"Le site n'a pas enregistré le diaporama : {exception.Message}"];
        }
        finally
        {
            access.Release();
            IsSaving = false;
            NotifyAvailability();
        }
    }

    private bool CanReset() => IsModified && !IsSaving;

    /// <summary>Revient au diaporama du site, éventuellement modifié entre-temps.</summary>
    [RelayCommand(CanExecute = nameof(CanReset))]
    private void Reset() => Show(CarouselDraft.From(site!));

    #endregion

    private SlideViewModel CreateSlide(SlideDraft draft, bool isOnWebsite)
    {
        var slide = new SlideViewModel(draft, isOnWebsite, previews, OnContentChanged);
        LinkToProject(slide);
        return slide;
    }

    private void LinkToProject(SlideViewModel slide)
    {
        if (projects is not null)
        {
            slide.SetProject(projects.GetValueOrDefault(PathKey(slide.Path)));
        }
    }

    private IEnumerable<CatalogRowViewModel> Proposals(CatalogViewModel catalog)
    {
        var shown = Slides.Select(slide => PathKey(slide.Path)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return catalog.AllRows
            .Where(row => row.Status == WebStatus.Online && shown.Add(PathKey(row.Entry.Project!.Path)))
            .OrderBy(row => row.Position);
    }

    private static string PathKey(string path) => path.Trim('/');

    private void OnContentChanged()
    {
        if (isLoadingDraft)
        {
            return;
        }

        SuccessMessage = null;
        UpdateChanges();
    }

    private void UpdateChanges()
    {
        foreach (var (index, slide) in Slides.Index())
        {
            slide.Rank = index + 1;
        }

        Changes = site is null ? [] : BuildDraft().ChangesFrom(CarouselDraft.From(site));
        MoveUpCommand.NotifyCanExecuteChanged();
        MoveDownCommand.NotifyCanExecuteChanged();
        NotifyAvailability();
    }

    private void NotifyAvailability()
    {
        OnPropertyChanged(nameof(IsAvailable));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(CanAdd));
        OnPropertyChanged(nameof(CountLabel));
    }
}
