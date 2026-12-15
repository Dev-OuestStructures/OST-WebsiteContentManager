using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;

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

    /// <summary>Message quand rien ne correspond à la recherche.</summary>
    public required string EmptyText { get; init; }

    /// <summary>Autre possibilité, proposée sous la liste ; null : aucune.</summary>
    public string? AlternativeLabel { get; init; }
    public ICommand? AlternativeCommand { get; init; }
    public bool HasAlternative => AlternativeCommand is not null;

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
    }

    public void Pick(CatalogRowViewModel row) => onPicked(row);

    partial void OnSearchTextChanged(string value) => Search();

    private void Search()
    {
        var words = CatalogRowViewModel.SearchWords(SearchText);
        Rows = [.. proposed.Where(row => row.Contains(words))];
    }
}
