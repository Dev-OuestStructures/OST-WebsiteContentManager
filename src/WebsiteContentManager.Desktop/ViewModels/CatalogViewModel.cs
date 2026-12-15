using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using WebsiteContentManager.Domain.Catalog;
using WebsiteContentManager.Domain.Matching;

namespace WebsiteContentManager.Desktop.ViewModels;

/// <summary>Liste des affaires et projets : recherche instantanée et filtres rapides.</summary>
public sealed partial class CatalogViewModel : ObservableObject
{
    private static readonly TimeSpan SearchDelay = TimeSpan.FromMilliseconds(150);

    private IReadOnlyList<CatalogRowViewModel> allRows = [];
    private CancellationTokenSource? pendingSearch;

    public CatalogViewModel()
    {
        Filters = new ObservableCollection<FilterOption>(FilterOption.CreateAll());
        selectedFilter = Filters[0];
    }

    public ObservableCollection<FilterOption> Filters { get; }

    [ObservableProperty]
    private IReadOnlyList<CatalogRowViewModel> visibleRows = [];

    [ObservableProperty]
    private string searchText = string.Empty;

    [ObservableProperty]
    private FilterOption selectedFilter;

    [ObservableProperty]
    private CatalogRowViewModel? selectedRow;

    public IReadOnlyList<CatalogRowViewModel> AllRows => allRows;

    public string Summary => $"{VisibleRows.Count:N0} ligne(s) affichée(s) sur {allRows.Count:N0}";

    public int TotalCount => allRows.Count;

    public void Load(IEnumerable<CatalogEntry> entries)
    {
        var selectedKey = SelectedRow?.Key;
        allRows = entries
            .Select(entry => new CatalogRowViewModel(entry))
            .OrderBy(row => row.StatusOrder)
            .ThenByDescending(row => row.Year)
            .ThenByDescending(row => row.Code, StringComparer.Ordinal)
            .ToList();
        ApplyFilter();
        SelectedRow = selectedKey is null ? null : allRows.FirstOrDefault(row => row.Key == selectedKey);
    }

    public CatalogRowViewModel? Find(string key) => allRows.FirstOrDefault(row => row.Key == key);

    /// <summary>Recalcule les compteurs des pastilles et la liste visible.</summary>
    public void ApplyFilter()
    {
        foreach (var filter in Filters)
        {
            filter.Count = allRows.Count(filter.Matches);
        }

        var selected = SelectedRow;
        var words = TextNormalizer.Normalize(SearchText).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        VisibleRows = allRows
            .Where(SelectedFilter.Matches)
            .Where(row => words.All(word => row.SearchKey.Contains(word, StringComparison.Ordinal)))
            .ToList();
        if (selected is not null && VisibleRows.Contains(selected))
        {
            SelectedRow = selected;
        }

        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(TotalCount));
    }

    partial void OnSelectedFilterChanged(FilterOption value) => ApplyFilter();

    /// <summary>Recherche lancée après une courte pause de frappe.</summary>
    partial void OnSearchTextChanged(string value)
    {
        pendingSearch?.Cancel();
        pendingSearch = new CancellationTokenSource();
        var token = pendingSearch.Token;
        _ = Task.Delay(SearchDelay, token).ContinueWith(
            _ => ApplyFilter(),
            token,
            TaskContinuationOptions.OnlyOnRanToCompletion,
            TaskScheduler.FromCurrentSynchronizationContext());
    }
}
