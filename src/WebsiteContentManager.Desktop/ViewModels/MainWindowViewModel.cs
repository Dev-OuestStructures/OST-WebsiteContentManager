using System.ComponentModel;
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
/// de l'accueil et rapprochement. Garde en mémoire les fiches modifiées non
/// publiées et les projets en cours de création.
/// </summary>
public sealed partial class MainWindowViewModel : ObservableObject
{
    private readonly CatalogLoader loader;
    private readonly WebsiteWatcher watcher;
    private readonly EditorFactory editorFactory;
    private readonly IUserInteraction userInteraction;
    /// <summary>Fiches modifiées et pas encore publiées, par clé de ligne.</summary>
    private readonly Dictionary<string, ProjectEditorViewModel> pendingEditors = [];
    /// <summary>Projets sans affaire en cours de création : ni dans la base, ni sur le site.</summary>
    private readonly List<CatalogEntry> newProjects = [];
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
        Catalog.PropertyChanged += OnCatalogPropertyChanged;
        NewProjectPicker = new RowPickerViewModel(
            () => Catalog.AllRows
                .Where(row => row.Status == WebStatus.Absent && !row.IsNewProject)
                .OrderByDescending(row => row.Year)
                .ThenByDescending(row => row.Code, StringComparer.Ordinal),
            Catalog.Reveal)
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

    /// <summary>« Nouveau projet » : affaires pas encore sur le site, ou projet sans affaire.</summary>
    public RowPickerViewModel NewProjectPicker { get; }

    public Appearance Appearance { get; }

    [ObservableProperty]
    private ProjectEditorViewModel? editor;

    /// <summary>0 : projets ; 1 : accueil ; 2 : rapprochement.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsProjectsSection), nameof(IsHomeSection), nameof(IsMatchingSection))]
    private int selectedTab;

    public bool IsProjectsSection => SelectedTab == 0;
    public bool IsHomeSection => SelectedTab == 1;
    public bool IsMatchingSection => SelectedTab == 2;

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
    public bool HasPendingChanges => Catalog.Order.IsModified || Carousel.IsModified || pendingEditors.Values.Any(editor => editor.IsDirty);

    partial void OnWarningsChanged(IReadOnlyList<string> value) => OnPropertyChanged(nameof(HasWarnings));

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
        interruption =>
        {
            IsLive = interruption is null;
            LiveDetails = interruption is null
                ? "Les changements faits sur le site apparaissent ici automatiquement."
                : $"Suivi automatique interrompu : {interruption}. Nouvel essai en cours ; F5 pour actualiser.";
        },
        cancellationToken);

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

        MarkPendingRows();
        if (Editor is null && Catalog.SelectedRow is { } row)
        {
            Editor = EditorFor(row);
        }

        Matching.Load(loaded);
        (StatusText, StatusDetails) = Summary(loaded);
    }

    private void UpdateEditors(IReadOnlyList<CatalogEntry> entries, bool isWebsiteAvailable)
    {
        if (!isWebsiteAvailable)
        {
            // Site en panne : projets inconnus, et non supprimés. Les saisies en cours restent telles quelles.
            Editor = Editor is { IsDirty: true } ? Editor : null;
            return;
        }

        var editors = pendingEditors.Values.ToHashSet();
        if (Editor is not null)
        {
            editors.Add(Editor);
        }

        foreach (var editor in editors)
        {
            var fresh = CatalogEntry.FindSame(entries, editor.Entry);
            if (fresh is null && !editor.IsDirty)
            {
                Editor = null;
                continue;
            }

            editor.UpdateFromWebsite(fresh, types, materials);
        }

        // Un projet renommé ou relié à une affaire a changé de ligne.
        pendingEditors.Clear();
        foreach (var editor in editors.Where(editor => editor.IsDirty))
        {
            pendingEditors[editor.Entry.Key] = editor;
        }
    }

    /// <summary>Appelé à la fermeture : confirmation si des modifications n'ont pas été publiées.</summary>
    public async Task<bool> CanCloseAsync()
    {
        if (!HasPendingChanges)
        {
            return true;
        }

        var pending = new List<string>();
        if (pendingEditors.Values.Count(editor => editor.IsDirty) is var count and > 0)
        {
            pending.Add(count == 1 ? "1 fiche modifiée" : $"{count} fiches modifiées");
        }

        if (Catalog.Order.IsModified)
        {
            pending.Add("le nouvel ordre des projets");
        }

        if (Carousel.IsModified)
        {
            pending.Add("le diaporama de l'accueil");
        }

        return await userInteraction.ConfirmAsync(
            "Modifications non enregistrées",
            $"Pas encore sur le site : {string.Join(", ", pending)}. Quitter quand même ?",
            "Quitter sans enregistrer");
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

    /// <summary>Ouvre la fiche vide d'un projet sans affaire ; celle déjà ouverte si rien n'y est saisi.</summary>
    [RelayCommand]
    private void CreateProject()
    {
        var entry = newProjects.Find(project => !pendingEditors.ContainsKey(project.Key));
        if (entry is null)
        {
            entry = CatalogEntry.ForNewProject(DateTime.Today.Year);
            newProjects.Add(entry);
            Catalog.Add(entry);
        }

        Catalog.Reveal(Catalog.Find(entry.Key)!);
    }

    private static (string Text, string Details) Summary(CatalogSnapshot loaded)
    {
        var affaires = loaded.Entries.Count(e => e.Affaire is not null);
        // Un projet relié à un numéro en double dans la base apparaît sur deux lignes.
        var projects = loaded.Entries.Select(e => e.Project).OfType<WebProject>().DistinctBy(project => project.Slug).ToList();
        var online = projects.Count(project => project.Content.Published);
        return ($"{online:N0} en ligne", $"{affaires:N0} affaires · {projects.Count:N0} projets sur le site");
    }

    private void OnCatalogPropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        // Sélection vidée (filtre, rechargement) : la fiche affichée reste ouverte.
        if (args.PropertyName == nameof(CatalogViewModel.SelectedRow) && Catalog.SelectedRow is { } row)
        {
            Editor = EditorFor(row);
        }
    }

    private ProjectEditorViewModel EditorFor(CatalogRowViewModel row)
    {
        if (Editor is { } current && current.Entry.Key == row.Key)
        {
            return current;
        }

        if (pendingEditors.TryGetValue(row.Key, out var pending))
        {
            return pending;
        }

        var editor = editorFactory.Create(row.Entry, types, materials);
        editor.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(ProjectEditorViewModel.IsDirty))
            {
                TrackDirtyState(editor);
            }
            else if (args.PropertyName == nameof(ProjectEditorViewModel.Title) && editor.IsNewProject && Catalog.Find(editor.Entry.Key) is { } newRow)
            {
                newRow.DraftTitle = editor.Title;
            }
        };
        editor.PublishedToWebsite += (_, previous) => OnPublished(editor, previous);
        editor.Abandoned += (_, _) => OnAbandoned(editor);
        return editor;
    }

    private void TrackDirtyState(ProjectEditorViewModel editor)
    {
        var key = editor.Entry.Key;
        if (editor.IsDirty)
        {
            pendingEditors[key] = editor;
        }
        else
        {
            pendingEditors.Remove(key);
        }

        if (Catalog.Find(key) is { } row)
        {
            row.IsModified = editor.IsDirty;
            Catalog.RefreshCounts();
        }

        OnPropertyChanged(nameof(HasPendingChanges));
    }

    private void OnAbandoned(ProjectEditorViewModel editor)
    {
        Editor = Editor == editor ? null : Editor;
        if (newProjects.Remove(editor.Entry))
        {
            Catalog.Remove(editor.Entry.Key);
        }
    }

    private void OnPublished(ProjectEditorViewModel editor, CatalogEntry previous)
    {
        newProjects.Remove(previous);
        pendingEditors.Remove(previous.Key);
        Catalog.Replace(previous.Key, editor.Entry);
        OnPropertyChanged(nameof(HasPendingChanges));

        if (editor.Entry.Project is { } project)
        {
            // Sans effet pour un projet déjà connu ; un nouveau projet prend son rang.
            Catalog.Order.Insert(project.Slug, project.Position);
        }

        Catalog.ApplyFilter();
    }

    private void MarkPendingRows()
    {
        foreach (var row in Catalog.AllRows)
        {
            row.IsModified = pendingEditors.ContainsKey(row.Key);
        }

        Catalog.RefreshCounts();
    }
}
