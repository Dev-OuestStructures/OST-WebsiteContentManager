using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using WebsiteContentManager.Domain.Matching;

namespace WebsiteContentManager.Desktop.ViewModels;

/// <summary>
/// Choix d'une affaire ou d'un projet dans un menu : recherche instantanée sur
/// les lignes du catalogue (voir Views/RowPickerView).
/// </summary>
/// <param name="source">Lignes proposées, relues à chaque ouverture.</param>
/// <param name="onPicked">Ligne choisie.</param>
public sealed partial class RowPickerViewModel(Func<IEnumerable<CatalogRowViewModel>> source, Action<CatalogRowViewModel> onPicked)
    : ObservableObject
{
    private IReadOnlyList<CatalogRowViewModel> proposed = [];

    /// <summary>Ce que le menu ajoute, et où.</summary>
    public required string Title { get; init; }

    /// <summary>Ce que la liste contient.</summary>
    public required string Description { get; init; }

    /// <summary>Message quand rien ne correspond à la recherche.</summary>
    public required string EmptyText { get; init; }

    /// <summary>Autre possibilité, proposée sous la liste ; null : aucune.</summary>
    public string? AlternativeLabel { get; init; }
    public ICommand? AlternativeCommand { get; init; }
    public bool HasAlternative => AlternativeCommand is not null;

    /// <summary>Menu affiché : le reste de la fenêtre passe alors en retrait.</summary>
    [ObservableProperty]
    private bool isOpen;

    [ObservableProperty]
    private string searchText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    private IReadOnlyList<CatalogRowViewModel> rows = [];

    public bool IsEmpty => Rows.Count == 0;

    /// <summary>Le menu s'ouvre : liste à jour, recherche vide.</summary>
    public void Open()
    {
        proposed = [.. source()];
        SearchText = string.Empty;
        Search();
        IsOpen = true;
    }

    /// <summary>Le menu se referme, avec ou sans choix.</summary>
    public void Close() => IsOpen = false;

    public void Pick(CatalogRowViewModel row) => onPicked(row);

    partial void OnSearchTextChanged(string value) => Search();

    private void Search()
    {
        var query = SearchQuery.Parse(SearchText);
        Rows = [.. proposed.Where(row => row.Matches(query))];
    }
}
