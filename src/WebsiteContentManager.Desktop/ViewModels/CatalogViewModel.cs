using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WebsiteContentManager.Desktop.Services;
using WebsiteContentManager.Domain.Catalog;

namespace WebsiteContentManager.Desktop.ViewModels;

/// <summary>
/// Liste des affaires et projets : recherche instantanée, filtres rapides,
/// tri, et réordonnancement des projets du site.
/// </summary>
public sealed partial class CatalogViewModel : ObservableObject, IReorderHost
{
    private static readonly TimeSpan SearchDelay = TimeSpan.FromMilliseconds(150);
    /// <summary>Au-delà, remplacer la liste affichée est plus rapide que l'ajuster ligne par ligne.</summary>
    private const int MaxRowAdjustments = 20;

    private readonly ImagePreviewLoader previews;
    private readonly IUserInteraction userInteraction;
    private List<CatalogRowViewModel> allRows = [];
    private CancellationTokenSource? pendingSearch;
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
            Order.Load(entries
                .Select(entry => entry.Project)
                .OfType<Domain.Website.WebProject>()
                .OrderBy(project => project.Position)
                .Select(project => project.Slug)
                // Un projet relié à un numéro en double dans la base apparaît sur deux lignes.
                .Distinct()
                .ToList());
        }

        RefreshPositions();
        ApplyFilter();
        SelectedRow = FindSame(selectedEntry);
        lastSelected = SelectedRow ?? FindSame(lastEntry);
    }

    public CatalogRowViewModel? Find(string key) => allRows.FirstOrDefault(row => row.Key == key);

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

    /// <summary>Choisit une ligne et la montre, quitte à effacer la recherche et le filtre qui la cachent.</summary>
    public void Reveal(CatalogRowViewModel row)
    {
        if (!VisibleRows.Contains(row))
        {
            ShowAll();
            // La recherche s'efface normalement après une courte pause.
            pendingSearch?.Cancel();
            ApplyFilter();
        }

        SelectedRow = row;
        RowRevealed?.Invoke(this, row);
    }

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
        UpdateVisibleRows(ComputeVisibleRows());

        if (selected is not null && VisibleRows.Contains(selected))
        {
            SelectedRow = selected;
        }

        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(TotalCount));
        OnPropertyChanged(nameof(IsEmpty));
    }

    private void ApplyCriteria()
    {
        ApplyFilter();
        CriteriaChanged?.Invoke(this, EventArgs.Empty);
    }

    private List<CatalogRowViewModel> ComputeVisibleRows()
    {
        var words = CatalogRowViewModel.SearchWords(SearchText);
        var rows = allRows.Where(row => !row.IsNewProject && SelectedFilter.Matches(row) && row.Contains(words));
        // Un projet en cours de création reste en tête, quels que soient la recherche, le filtre et le tri.
        return [.. allRows.Where(row => row.IsNewProject), .. SelectedSort.Apply(rows, IsDescending)];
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
    partial void OnSearchTextChanged(string value)
    {
        pendingSearch?.Cancel();
        pendingSearch = new CancellationTokenSource();
        var token = pendingSearch.Token;
        _ = Task.Delay(SearchDelay, token).ContinueWith(
            _ => ApplyCriteria(),
            token,
            TaskContinuationOptions.OnlyOnRanToCompletion,
            TaskScheduler.FromCurrentSynchronizationContext());
    }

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

    private bool CanOpenOnWebsite() => SelectedRow?.IsOnWebsite == true;

    [RelayCommand(CanExecute = nameof(CanOpenOnWebsite))]
    private void OpenOnWebsite()
    {
        if (SelectedRow?.Entry.Project is { } project)
        {
            userInteraction.OpenUrl(project.PageUrl);
        }
    }

    #region Ordre du site

    private bool CanMove(CatalogRowViewModel? row) => IsSiteOrder && !Order.IsSaving && row?.Position is not null;

    private bool CanMoveSelected() => CanMove(SelectedRow);

    bool IReorderHost.CanDrag(object item) => CanMove(item as CatalogRowViewModel);

    bool IReorderHost.CanDrop(object item, object target) => CanMove(target as CatalogRowViewModel);

    void IReorderHost.Reorder(object item, object target, bool after)
    {
        if (item is CatalogRowViewModel { Slug: { } slug } row
            && target is CatalogRowViewModel { Slug: { } targetSlug }
            && CanMove(row))
        {
            Order.MoveNextTo(slug, targetSlug, after);
        }
    }

    /// <summary>Monte d'une ligne visible, même dans une liste filtrée.</summary>
    [RelayCommand(CanExecute = nameof(CanMoveSelected))]
    private void MoveUp() => MoveSelectedBy(-1);

    /// <summary>Descend d'une ligne visible, même dans une liste filtrée.</summary>
    [RelayCommand(CanExecute = nameof(CanMoveSelected))]
    private void MoveDown() => MoveSelectedBy(+1);

    [RelayCommand(CanExecute = nameof(CanMoveSelected))]
    private void MoveFirst() => MoveSelected(slug => Order.MoveTo(slug, 0));

    [RelayCommand(CanExecute = nameof(CanMoveSelected))]
    private void MoveLast() => MoveSelected(slug => Order.MoveTo(slug, Order.Count - 1));

    [RelayCommand(CanExecute = nameof(CanMoveSelected))]
    private async Task MoveToPositionAsync()
    {
        if (SelectedRow is not { Position: { } position } row)
        {
            return;
        }

        var rank = await userInteraction.AskNumberAsync(
            "Placer à une position",
            $"Position de « {row.Title} » sur le site (1 = en premier, {Order.Count} = en dernier) :",
            position + 1, 1, Order.Count, "Placer");
        if (rank is { } value)
        {
            MoveSelected(slug => Order.MoveTo(slug, value - 1));
        }
    }

    private void MoveSelectedBy(int offset)
    {
        var index = VisibleRows.IndexOf(SelectedRow!) + offset;
        if (index >= 0 && index < VisibleRows.Count && VisibleRows[index].Slug is { } target)
        {
            MoveSelected(slug => Order.MoveNextTo(slug, target, after: offset > 0));
        }
    }

    private void MoveSelected(Func<string, bool> move)
    {
        if (SelectedRow is { Slug: { } slug } row && move(slug))
        {
            RowRevealed?.Invoke(this, row);
        }
    }

    private void OnOrderChanged()
    {
        RefreshPositions();
        NotifyMoveCommands();
        if (IsSiteOrder)
        {
            var selected = SelectedRow;
            UpdateVisibleRows(ComputeVisibleRows());
            SelectedRow = selected;
        }
    }

    private void RefreshPositions()
    {
        foreach (var row in allRows)
        {
            row.Position = Order.PositionOf(row.Slug);
        }
    }

    /// <summary>
    /// Affiche ces lignes. Pour quelques lignes ajoutées, retirées, ou une
    /// seule déplacée, la liste affichée est ajustée et garde son défilement.
    /// </summary>
    private void UpdateVisibleRows(List<CatalogRowViewModel> wanted)
    {
        if (VisibleRows.SequenceEqual(wanted))
        {
            return;
        }

        if (!TryAddAndRemoveRows(wanted) || !(VisibleRows.SequenceEqual(wanted) || TryMoveSingleRow(wanted)))
        {
            VisibleRows = new ObservableCollection<CatalogRowViewModel>(wanted);
        }
    }

    private bool TryAddAndRemoveRows(List<CatalogRowViewModel> wanted)
    {
        var shown = VisibleRows.ToHashSet();
        var kept = wanted.ToHashSet();
        var removed = VisibleRows.Where(row => !kept.Contains(row)).ToList();
        var added = wanted.Index().Where(item => !shown.Contains(item.Item)).ToList();
        if (removed.Count + added.Count > MaxRowAdjustments)
        {
            return false;
        }

        removed.ForEach(row => VisibleRows.Remove(row));
        added.ForEach(item => VisibleRows.Insert(Math.Min(item.Index, VisibleRows.Count), item.Item));
        return true;
    }

    private bool TryMoveSingleRow(List<CatalogRowViewModel> wanted)
    {
        if (wanted.Count != VisibleRows.Count)
        {
            return false;
        }

        var first = 0;
        while (wanted[first] == VisibleRows[first])
        {
            first++;
        }

        var last = wanted.Count - 1;
        while (wanted[last] == VisibleRows[last])
        {
            last--;
        }

        if (wanted[last] == VisibleRows[first])
        {
            VisibleRows.Move(first, last);
        }
        else if (wanted[first] == VisibleRows[last])
        {
            VisibleRows.Move(last, first);
        }

        return VisibleRows.SequenceEqual(wanted);
    }

    private void NotifyMoveCommands()
    {
        MoveUpCommand.NotifyCanExecuteChanged();
        MoveDownCommand.NotifyCanExecuteChanged();
        MoveFirstCommand.NotifyCanExecuteChanged();
        MoveLastCommand.NotifyCanExecuteChanged();
        MoveToPositionCommand.NotifyCanExecuteChanged();
    }

    #endregion
}
