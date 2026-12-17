using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using WebsiteContentManager.Application.Abstractions;
using WebsiteContentManager.Application.Home;
using WebsiteContentManager.Desktop.Services;
using WebsiteContentManager.Domain.Catalog;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Desktop.ViewModels;

/// <summary>
/// Diaporama de la page d'accueil : projets à la une, leur ordre, leur titre et
/// leur photo. Comme pour une fiche, rien n'est en ligne avant l'enregistrement.
/// </summary>
/// <remarks>
/// La classe est répartie en fichiers, un par sujet :
/// <list type="bullet">
/// <item>ici : état du diaporama et suivi des modifications ;</item>
/// <item><c>.Editing</c> : ajout, retrait, ordre et photos des diapositives ;</item>
/// <item><c>.Saving</c> : enregistrement sur le site et annulation ;</item>
/// <item><c>.WebsiteChanges</c> : lecture du site et changements faits ailleurs pendant la préparation.</item>
/// </list>
/// </remarks>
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
    /// <summary>Vrai pendant que le diaporama du site s'affiche : ce ne sont pas des modifications.</summary>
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

    /// <summary>Contenu actuel du diaporama, tel qu'il serait enregistré.</summary>
    public CarouselDraft BuildDraft() => new(IsVisible, [.. Slides.Select(slide => slide.ToDraft())]);

    private SlideViewModel CreateSlide(SlideDraft draft, bool isOnWebsite)
    {
        var slide = new SlideViewModel(draft, isOnWebsite, previews, OnContentChanged);
        LinkToProject(slide);
        return slide;
    }

    /// <summary>Indique à la diapositive vers quel projet du site elle mène.</summary>
    private void LinkToProject(SlideViewModel slide)
    {
        if (projects is not null)
        {
            slide.SetProject(projects.GetValueOrDefault(PathKey(slide.Path)));
        }
    }

    /// <summary>Adresse d'une page, comparable d'une source à l'autre (« /projet/x/ » = « projet/x »).</summary>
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
