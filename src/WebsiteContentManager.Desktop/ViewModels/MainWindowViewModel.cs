using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WebsiteContentManager.Application.Catalog;
using WebsiteContentManager.Desktop.Services;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Desktop.ViewModels;

/// <summary>
/// Fenêtre principale : liste à gauche, fiche à droite, onglet de
/// rapprochement. Garde en mémoire les fiches modifiées non publiées.
/// </summary>
public sealed partial class MainWindowViewModel : ObservableObject
{
    private readonly CatalogLoader loader;
    private readonly EditorFactory editorFactory;
    private readonly IUserInteraction userInteraction;
    /// <summary>Fiches modifiées et pas encore publiées, par clé de ligne.</summary>
    private readonly Dictionary<string, ProjectEditorViewModel> pendingEditors = [];
    private IReadOnlyList<Category> types = [];
    private IReadOnlyList<Category> materials = [];
    private string? editorKey;

    public MainWindowViewModel(
        CatalogLoader loader,
        EditorFactory editorFactory,
        CatalogViewModel catalog,
        MatchingViewModel matching,
        IUserInteraction userInteraction)
    {
        this.loader = loader;
        this.editorFactory = editorFactory;
        this.userInteraction = userInteraction;
        Catalog = catalog;
        Matching = matching;
        Matching.Linked += async (_, _) => await LoadAsync();
        Catalog.PropertyChanged += OnCatalogPropertyChanged;
    }

    public CatalogViewModel Catalog { get; }
    public MatchingViewModel Matching { get; }

    [ObservableProperty]
    private ProjectEditorViewModel? editor;

    /// <summary>0 : projets ; 1 : rapprochement.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsProjectsSection), nameof(IsMatchingSection))]
    private int selectedTab;

    public bool IsProjectsSection => SelectedTab == 0;
    public bool IsMatchingSection => SelectedTab == 1;

    [ObservableProperty]
    private bool isDatabaseAvailable = true;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LoadCommand))]
    private bool isLoading;

    [ObservableProperty]
    private string statusText = "Chargement…";

    [ObservableProperty]
    private IReadOnlyList<string> warnings = [];

    [ObservableProperty]
    private bool isWebsiteAvailable = true;

    public bool HasWarnings => Warnings.Count > 0;
    public bool HasPendingChanges => Catalog.Order.IsModified || pendingEditors.Values.Any(editor => editor.IsDirty);

    partial void OnWarningsChanged(IReadOnlyList<string> value) => OnPropertyChanged(nameof(HasWarnings));

    private bool CanLoad() => !IsLoading;

    /// <summary>Charge (ou recharge) la base et le site, en conservant les fiches en cours de modification.</summary>
    [RelayCommand(CanExecute = nameof(CanLoad))]
    private async Task LoadAsync()
    {
        IsLoading = true;
        StatusText = "Chargement des affaires et du site…";
        try
        {
            var snapshot = await loader.LoadAsync(CancellationToken.None);
            types = snapshot.Types;
            materials = snapshot.Materials;
            Warnings = snapshot.Warnings;
            IsWebsiteAvailable = snapshot.IsWebsiteAvailable;
            IsDatabaseAvailable = snapshot.IsDatabaseAvailable;
            if (Editor is { IsDirty: false })
            {
                // Fiche sans modification : recréée à partir des données fraîches.
                Editor = null;
                editorKey = null;
            }

            Catalog.Load(snapshot.Entries, snapshot.IsWebsiteAvailable);
            MarkPendingRows();
            Matching.Load(snapshot);
            StatusText = Summary(snapshot);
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
            IsLoading = false;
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

        return await userInteraction.ConfirmAsync(
            "Modifications non enregistrées",
            $"Pas encore sur le site : {string.Join(" et ", pending)}. Quitter quand même ?",
            "Quitter sans enregistrer");
    }

    private static string Summary(CatalogSnapshot snapshot)
    {
        var affaires = snapshot.Entries.Count(e => e.Affaire is not null);
        var projects = snapshot.Entries.Count(e => e.Project is not null);
        return $"{affaires:N0} affaires · {projects:N0} projets sur le site";
    }

    private void OnCatalogPropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        // Sélection vidée (filtre, rechargement) : la fiche affichée reste ouverte.
        if (args.PropertyName == nameof(CatalogViewModel.SelectedRow) && Catalog.SelectedRow is { } row)
        {
            Editor = EditorFor(row);
            editorKey = row.Key;
        }
    }

    private ProjectEditorViewModel EditorFor(CatalogRowViewModel row)
    {
        if (Editor is { } current && editorKey == row.Key)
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
                TrackDirtyState(row.Key, editor);
            }
        };
        editor.PublishedToWebsite += (_, project) => OnPublished(row.Key, editor);
        return editor;
    }

    private void TrackDirtyState(string key, ProjectEditorViewModel editor)
    {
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
        }

        OnPropertyChanged(nameof(HasPendingChanges));
    }

    private void OnPublished(string key, ProjectEditorViewModel editor)
    {
        if (Catalog.Find(key) is { } row)
        {
            row.Entry = editor.Entry;
        }

        if (editor.Entry.Project is { } project)
        {
            // Sans effet pour un projet déjà connu ; un nouveau projet prend son rang.
            Catalog.Order.Insert(project.Slug, project.Position);
        }

        Catalog.ApplyFilter();
    }

    private void MarkPendingRows()
    {
        foreach (var (key, editor) in pendingEditors)
        {
            if (Catalog.Find(key) is { } row)
            {
                row.IsModified = editor.IsDirty;
            }
        }
    }
}
