using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WebsiteContentManager.Desktop.Services;
using WebsiteContentManager.Domain.Catalog;
using WebsiteContentManager.Domain.Matching;

namespace WebsiteContentManager.Desktop.ViewModels;

/// <summary>
/// Liste des affaires et projets : recherche instantanée, filtres rapides et
/// tri. Le changement de l'ordre du site est dans CatalogViewModel.SiteOrder.cs.
/// </summary>
public sealed partial class CatalogViewModel : ObservableObject, IReorderHost, IDisposable
{
    private static readonly TimeSpan SearchDelay = TimeSpan.FromMilliseconds(150);
    /// <summary>Au-delà, remplacer la liste affichée est plus rapide que l'ajuster ligne par ligne.</summary>
    private const int MaxRowAdjustments = 20;

    private readonly ImagePreviewLoader previews;
    private readonly IUserInteraction userInteraction;
    private readonly Debouncer searchDebouncer = new(SearchDelay);
    private List<CatalogRowViewModel> allRows = [];
    /// <summary>Dernière ligne choisie : retrouvée quand un filtre la fait réapparaître.</summary>
    private CatalogRowViewModel? lastSelected;

    public CatalogViewModel(SiteOrderViewModel order, ImagePreviewLoader previews, IUserInteraction userInteraction)
    {
        this.previews = previews;
        this.userInteraction = userInteraction;
        Order = order;
        Order.Changed += (_, _) => OnOrderChanged();
        Filters = new ObservableCollection<FilterOption>(FilterOption.CreateAll());
        selectedFilter = Filters[0];
        selectedFilter.IsActive = true;
        selectedSort = SortOptions[0];
    }

    public SiteOrderViewModel Order { get; }
    public ObservableCollection<FilterOption> Filters { get; }
    public IReadOnlyList<SortOption> SortOptions { get; } = SortOption.CreateAll();

    /// <summary>Ligne déplacée au clavier ou au menu, ou choisie ailleurs que dans la liste : la vue la rend visible et active.</summary>
    public event EventHandler<CatalogRowViewModel>? RowRevealed;

    /// <summary>Recherche, filtre ou tri changé : la vue revient en haut de la liste.</summary>
    public event EventHandler? CriteriaChanged;

    [ObservableProperty]
    private ObservableCollection<CatalogRowViewModel> visibleRows = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSearchText), nameof(HasCriteria))]
    private string searchText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCriteria))]
    private FilterOption selectedFilter;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSiteOrder), nameof(HasCriteria), nameof(Summary))]
    private SortOption selectedSort;

    [ObservableProperty]
    private bool isDescending;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(MoveUpCommand), nameof(MoveDownCommand), nameof(MoveFirstCommand),
        nameof(MoveLastCommand), nameof(MoveToPositionCommand), nameof(OpenOnWebsiteCommand))]
    private CatalogRowViewModel? selectedRow;

    public IReadOnlyList<CatalogRowViewModel> AllRows => allRows;
    public bool HasSearchText => SearchText.Length > 0;
    public bool IsSiteOrder => SelectedSort.Sort == CatalogSort.SiteOrder;
    /// <summary>Aucun résultat pour la recherche et le filtre choisis.</summary>
    public bool IsEmpty => allRows.Count > 0 && VisibleRows.Count == 0;
    public int TotalCount => allRows.Count;
    /// <summary>La liste n'est pas dans son état habituel (tout, dans l'ordre du site).</summary>
    public bool HasCriteria => HasSearchText || SelectedFilter != Filters[0] || !IsSiteOrder;

    public string Summary
    {
        get
        {
            var count = VisibleRows.Count == allRows.Count
                ? $"{allRows.Count:N0} lignes"
                : $"{VisibleRows.Count:N0} sur {allRows.Count:N0}";
            return IsSiteOrder ? count : $"{count}, tri : {SelectedSort.Label.ToLower(CultureInfo.CurrentCulture)}";
        }
    }

    /// <summary>
    /// Charge ou met à jour la liste. Les lignes déjà connues sont gardées :
    /// sélection, défilement et vignettes ne bougent pas.
    /// </summary>
    /// <param name="isWebsiteAvailable">Faux : site en panne, l'ordre connu et les déplacements en cours sont gardés.</param>
    public void Load(IReadOnlyList<CatalogEntry> entries, bool isWebsiteAvailable)
    {
        var selectedEntry = SelectedRow?.Entry;
        var lastEntry = lastSelected?.Entry;
        var known = allRows.ToDictionary(row => row.Key);
        allRows = entries.Select(entry => Reuse(known, entry)).ToList();
        if (isWebsiteAvailable)
        {
            Order.Load(entries.DistinctProjects().OrderBy(project => project.Position).Select(project => project.Slug).ToList());
        }

        RefreshPositions();
        ApplyFilter();
        SelectedRow = FindSame(selectedEntry);
        lastSelected = SelectedRow ?? FindSame(lastEntry);
    }

    public CatalogRowViewModel? Find(string key) => allRows.FirstOrDefault(row => row.Key == key);

    /// <summary>Ajoute un projet en cours de création, en tête de liste.</summary>
    public CatalogRowViewModel Add(CatalogEntry entry)
    {
        var row = new CatalogRowViewModel(entry, previews);
        allRows.Insert(0, row);
        ApplyFilter();
        return row;
    }

    public void Remove(string key)
    {
        if (Find(key) is { } row)
        {
            allRows.Remove(row);
            lastSelected = lastSelected == row ? null : lastSelected;
            SelectedRow = SelectedRow == row ? null : SelectedRow;
            ApplyFilter();
        }
    }

    /// <summary>La fiche de cette ligne vient d'être enregistrée : un projet créé sans affaire change de clé.</summary>
    public void Replace(string previousKey, CatalogEntry entry)
    {
        var row = Find(previousKey);
        if (entry.Key != previousKey && row is not null && Find(entry.Key) is { } announced)
        {
            // Le site a annoncé le nouveau projet avant de répondre : il a déjà sa ligne.
            allRows.Remove(row);
            if (SelectedRow == row)
            {
                SelectedRow = announced;
            }

            row = announced;
        }

        if (row is not null)
        {
            row.Entry = entry;
            row.IsModified = false;
        }
    }

    /// <summary>Choisit une ligne et la montre, quitte à effacer la recherche et le filtre qui la cachent.</summary>
    public void Reveal(CatalogRowViewModel row)
    {
        if (!VisibleRows.Contains(row))
        {
            ShowAll();
            // La recherche s'efface normalement après une courte pause.
            searchDebouncer.Cancel();
            ApplyFilter();
        }

        SelectedRow = row;
        RowRevealed?.Invoke(this, row);
    }

    /// <summary>Recalcule les compteurs des filtres, sans toucher à la liste affichée.</summary>
    public void RefreshCounts()
    {
        foreach (var filter in Filters)
        {
            filter.Count = allRows.Count(filter.Matches);
        }
    }

    /// <summary>Recalcule les compteurs des filtres et la liste visible.</summary>
    public void ApplyFilter()
    {
        RefreshCounts();
        var selected = SelectedRow ?? lastSelected;
        ShowRows(ComputeVisibleRows());

        if (selected is not null && VisibleRows.Contains(selected))
        {
            SelectedRow = selected;
        }

        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(TotalCount));
        OnPropertyChanged(nameof(IsEmpty));
    }

    private CatalogRowViewModel? FindSame(CatalogEntry? entry) =>
        entry is not null && CatalogEntry.FindSame(allRows.Select(row => row.Entry), entry) is { } found ? Find(found.Key) : null;

    private CatalogRowViewModel Reuse(Dictionary<string, CatalogRowViewModel> known, CatalogEntry entry)
    {
        if (!known.TryGetValue(entry.Key, out var row))
        {
            return new CatalogRowViewModel(entry, previews);
        }

        row.Entry = entry;
        return row;
    }

    private void ApplyCriteria()
    {
        ApplyFilter();
        CriteriaChanged?.Invoke(this, EventArgs.Empty);
    }

    private List<CatalogRowViewModel> ComputeVisibleRows()
    {
        var query = SearchQuery.Parse(SearchText);
        var rows = allRows.Where(row => !row.IsNewProject && SelectedFilter.Matches(row) && row.Matches(query));
        // Un projet en cours de création reste en tête, quels que soient la recherche, le filtre et le tri.
        return [.. allRows.Where(row => row.IsNewProject), .. SelectedSort.Apply(rows, IsDescending)];
    }

    /// <summary>Affiche ces lignes, si possible sans perdre le défilement de la liste.</summary>
    private void ShowRows(List<CatalogRowViewModel> wanted)
    {
        if (!VisibleRows.TryUpdateInPlace(wanted, MaxRowAdjustments))
        {
            VisibleRows = new ObservableCollection<CatalogRowViewModel>(wanted);
        }
    }

    partial void OnSelectedRowChanged(CatalogRowViewModel? value) => lastSelected = value ?? lastSelected;

    partial void OnSelectedFilterChanged(FilterOption value)
    {
        foreach (var filter in Filters)
        {
            filter.IsActive = filter == value;
        }

        ApplyCriteria();
    }

    partial void OnSelectedSortChanged(SortOption value)
    {
        NotifyMoveCommands();
        if (IsDescending != value.StartsDescending)
        {
            // Le changement de sens recalcule la liste.
            IsDescending = value.StartsDescending;
        }
        else
        {
            ApplyCriteria();
        }
    }

    partial void OnIsDescendingChanged(bool value) => ApplyCriteria();

    /// <summary>Recherche lancée après une courte pause de frappe.</summary>
    partial void OnSearchTextChanged(string value) => searchDebouncer.Run(ApplyCriteria);

    [RelayCommand]
    private void ClearSearch() => SearchText = string.Empty;

    /// <summary>Recherche, filtre et tri remis à zéro.</summary>
    [RelayCommand]
    private void ShowAll()
    {
        SearchText = string.Empty;
        SelectedFilter = Filters[0];
        SelectedSort = SortOptions[0];
    }

    public void Dispose() => searchDebouncer.Dispose();

    private bool CanOpenOnWebsite() => SelectedRow?.PageLink is not null;

    [RelayCommand(CanExecute = nameof(CanOpenOnWebsite))]
    private void OpenOnWebsite()
    {
        if (SelectedRow?.PageLink is { } link)
        {
            userInteraction.OpenUrl(link.Url);
        }
    }
}
