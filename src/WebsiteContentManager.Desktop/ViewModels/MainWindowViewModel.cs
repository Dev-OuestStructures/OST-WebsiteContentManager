using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WebsiteContentManager.Application.Abstractions;
using WebsiteContentManager.Application.Catalog;
using WebsiteContentManager.Desktop.Services;
using WebsiteContentManager.Domain.Catalog;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Desktop.ViewModels;

/// <summary>
/// Fenêtre principale : projets (liste à gauche, fiche à droite), diaporama
/// de l'accueil et rapprochement. Charge la base et le site, puis suit les
/// changements du site. Les fiches ouvertes sont gérées dans MainWindowViewModel.Editors.cs.
/// </summary>
public sealed partial class MainWindowViewModel : ObservableObject
{
    // Rubriques du menu de gauche, dans l'ordre d'affichage (SelectedTab).
    private const int ProjectsTab = 0;
    private const int HomeTab = 1;
    private const int MatchingTab = 2;

    private readonly CatalogLoader loader;
    private readonly WebsiteWatcher watcher;
    private readonly IUserInteraction userInteraction;
    private IReadOnlyList<Category> types = [];
    private IReadOnlyList<Category> materials = [];
    private CatalogSnapshot? snapshot;
    /// <summary>Un chargement à la fois : complet (F5) ou demandé par le site.</summary>
    private readonly SemaphoreSlim loading = new(1, 1);
    /// <summary>Connexion de suivi en cours ; annulée pour en ouvrir une autre avec une nouvelle clé.</summary>
    private CancellationTokenSource? following;

    public MainWindowViewModel(
        CatalogLoader loader,
        WebsiteWatcher watcher,
        EditorFactory editorFactory,
        CatalogViewModel catalog,
        CarouselViewModel carousel,
        MatchingViewModel matching,
        SettingsViewModel settings,
        Appearance appearance,
        IUserInteraction userInteraction)
    {
        this.loader = loader;
        this.watcher = watcher;
        this.editorFactory = editorFactory;
        this.userInteraction = userInteraction;
        Catalog = catalog;
        Carousel = carousel;
        Matching = matching;
        Settings = settings;
        Appearance = appearance;
        Matching.Linked += async (_, _) => await LoadAsync();
        Settings.KeyChanged += async (_, _) =>
        {
            following?.Cancel();
            await LoadAsync();
        };
        Catalog.PropertyChanged += (_, args) =>
        {
            // Sélection vidée (filtre, rechargement) : la fiche affichée reste ouverte.
            if (args.PropertyName == nameof(CatalogViewModel.SelectedRow) && Catalog.SelectedRow is { } row)
            {
                Editor = EditorFor(row);
            }
        };
        NewProjectPicker = new RowPickerViewModel(AffairesToPublish, Catalog.Reveal)
        {
            Title = "Nouveau projet",
            Description = "Affaires qui ne sont pas encore sur le site",
            EmptyText = "Aucune affaire à publier ne correspond. Une affaire déjà sur le site se modifie depuis la liste.",
            AlternativeLabel = "Créer un projet sans affaire",
            AlternativeCommand = CreateProjectCommand,
        };
    }

    public CatalogViewModel Catalog { get; }
    public CarouselViewModel Carousel { get; }
    public MatchingViewModel Matching { get; }
    public SettingsViewModel Settings { get; }
    public Appearance Appearance { get; }

    /// <summary>« Nouveau projet » : affaires pas encore sur le site, ou projet sans affaire.</summary>
    public RowPickerViewModel NewProjectPicker { get; }

    /// <summary>Rubrique affichée : 0 projets, 1 accueil, 2 rapprochement.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsProjectsSection), nameof(IsHomeSection), nameof(IsMatchingSection))]
    private int selectedTab;

    public bool IsProjectsSection => SelectedTab == ProjectsTab;
    public bool IsHomeSection => SelectedTab == HomeTab;
    public bool IsMatchingSection => SelectedTab == MatchingTab;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DatabaseDetails))]
    private bool isDatabaseAvailable = true;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LoadCommand))]
    private bool isLoading;

    [ObservableProperty]
    private string statusText = "Chargement…";

    /// <summary>Contenu complet de la liste, en info-bulle.</summary>
    [ObservableProperty]
    private string? statusDetails;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasWarnings))]
    private IReadOnlyList<string> warnings = [];

    [ObservableProperty]
    private bool isWebsiteAvailable = true;

    /// <summary>Les changements du site arrivent d'eux-mêmes dans l'application.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WebsiteDetails))]
    private bool isLive;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WebsiteDetails))]
    private string liveDetails = "Connexion au suivi des changements du site…";

    public string DatabaseDetails => IsDatabaseAvailable
        ? "Base de gestion · connectée\nLes affaires y sont lues, jamais modifiées."
        : "Base de gestion · inaccessible";

    public string WebsiteDetails => $"{(IsLive ? "Site web · en direct" : "Site web")}\n{LiveDetails}";

    public bool HasWarnings => Warnings.Count > 0;

    public bool HasPendingChanges => Catalog.Order.IsModified || Carousel.IsModified || unpublishedEditors.DirtyCount > 0;

    private bool CanLoad() => !IsLoading;

    /// <summary>Charge (ou recharge) la base et le site, en conservant les fiches en cours de modification.</summary>
    [RelayCommand(CanExecute = nameof(CanLoad))]
    private async Task LoadAsync()
    {
        IsLoading = true;
        await Task.WhenAll(LoadCatalogAsync(), Carousel.LoadCommand.ExecuteAsync(null));
        IsLoading = false;
    }

    private async Task LoadCatalogAsync()
    {
        await loading.WaitAsync();
        try
        {
            StatusText = "Chargement…";
            Apply(await loader.LoadAsync(CancellationToken.None));
        }
        catch (Exception exception)
        {
            Warnings = [exception.Message];
            StatusText = "Chargement impossible.";
            IsDatabaseAvailable = false;
            IsWebsiteAvailable = false;
        }
        finally
        {
            loading.Release();
        }
    }

    /// <summary>Reporte les changements du site au fil de l'eau, jusqu'à la fermeture.</summary>
    public async Task FollowWebsiteAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            using var connection = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            following = connection;
            await WatchAsync(connection.Token);
            following = null;
        }
    }

    private Task WatchAsync(CancellationToken cancellationToken) => watcher.RunAsync(
        change => change.Content == WebsiteContent.HomeCarousel
            ? Carousel.RefreshAsync(change.Version, cancellationToken)
            : RefreshWebsiteAsync(change.Version, cancellationToken),
        ShowLiveState,
        cancellationToken);

    /// <param name="interruption">null : suivi actif ; sinon, raison de l'interruption.</param>
    private void ShowLiveState(string? interruption)
    {
        IsLive = interruption is null;
        LiveDetails = interruption is null
            ? "Les changements faits sur le site apparaissent ici automatiquement."
            : $"Suivi automatique interrompu : {interruption}. Nouvel essai en cours ; F5 pour actualiser.";
    }

    /// <summary>Le site annonce cette version : relu seulement si ce n'est pas celle affichée.</summary>
    private async Task RefreshWebsiteAsync(string version, CancellationToken cancellationToken)
    {
        await loading.WaitAsync(cancellationToken);
        try
        {
            if (snapshot?.WebsiteVersion != version)
            {
                Apply(snapshot is null
                    ? await loader.LoadAsync(cancellationToken)
                    : await loader.RefreshWebsiteAsync(snapshot, cancellationToken));
            }
        }
        finally
        {
            loading.Release();
        }
    }

    /// <summary>Répartit le catalogue chargé entre les fiches, la liste, le diaporama et le rapprochement.</summary>
    private void Apply(CatalogSnapshot loaded)
    {
        snapshot = loaded;
        types = loaded.Types;
        materials = loaded.Materials;
        Warnings = loaded.Warnings;
        IsWebsiteAvailable = loaded.IsWebsiteAvailable;
        IsDatabaseAvailable = loaded.IsDatabaseAvailable;
        // Fiches d'abord : la liste rouvre ensuite celle de la ligne choisie.
        IReadOnlyList<CatalogEntry> entries = [.. newProjects, .. loaded.Entries];
        UpdateEditors(entries, loaded.IsWebsiteAvailable);
        Catalog.Load(entries, loaded.IsWebsiteAvailable);
        if (loaded.IsWebsiteAvailable)
        {
            Carousel.SetProjects(loaded.Entries);
        }

        MarkUnpublishedRows();
        if (Editor is null && Catalog.SelectedRow is { } row)
        {
            Editor = EditorFor(row);
        }

        Matching.Load(loaded);
        (StatusText, StatusDetails) = Summary(loaded);
    }

    private static (string Text, string Details) Summary(CatalogSnapshot loaded)
    {
        var affaires = loaded.Entries.Count(entry => entry.Affaire is not null);
        var projects = loaded.Entries.DistinctProjects().ToList();
        var online = projects.Count(project => project.Content.Published);
        return ($"{online:N0} en ligne", $"{affaires:N0} affaires · {projects.Count:N0} projets sur le site");
    }

    /// <summary>Appelé à la fermeture : confirmation si des modifications n'ont pas été publiées.</summary>
    public async Task<bool> CanCloseAsync()
    {
        if (!HasPendingChanges)
        {
            return true;
        }

        return await userInteraction.ConfirmAsync(
            "Modifications non enregistrées",
            $"Pas encore sur le site : {string.Join(", ", DescribePendingChanges())}. Quitter quand même ?",
            "Quitter sans enregistrer");
    }

    private IEnumerable<string> DescribePendingChanges()
    {
        if (unpublishedEditors.DirtyCount is var count and > 0)
        {
            yield return count == 1 ? "1 fiche modifiée" : $"{count} fiches modifiées";
        }

        if (Catalog.Order.IsModified)
        {
            yield return "le nouvel ordre des projets";
        }

        if (Carousel.IsModified)
        {
            yield return "le diaporama de l'accueil";
        }
    }

    /// <summary>Ctrl+S : enregistre ce qui est à l'écran.</summary>
    [RelayCommand]
    private void Save()
    {
        IRelayCommand? save = IsHomeSection ? Carousel.SaveCommand : IsProjectsSection ? Editor?.PublishCommand : null;
        if (save?.CanExecute(null) == true)
        {
            save.Execute(null);
        }
    }

    /// <summary>Affaires proposées par « Nouveau projet » : pas encore sur le site, les plus récentes d'abord.</summary>
    private IEnumerable<CatalogRowViewModel> AffairesToPublish() => Catalog.AllRows
        .Where(row => row.Status == WebStatus.Absent && !row.IsNewProject)
        .OrderByDescending(row => row.Year)
        .ThenByDescending(row => row.Code, StringComparer.Ordinal);
}
