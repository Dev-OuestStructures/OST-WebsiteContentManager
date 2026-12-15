using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using WebsiteContentManager.Desktop.ViewModels;

namespace WebsiteContentManager.Desktop.Views;

public sealed partial class CatalogView : UserControl
{
    private CatalogViewModel? catalog;

    public CatalogView()
    {
        InitializeComponent();
        Rows.KeyDown += OnRowsKeyDown;
        DataContextChanged += (_, _) =>
        {
            if (catalog is not null)
            {
                catalog.RowRevealed -= OnRowRevealed;
                catalog.CriteriaChanged -= OnCriteriaChanged;
            }

            catalog = DataContext as CatalogViewModel;
            if (catalog is not null)
            {
                catalog.RowRevealed += OnRowRevealed;
                catalog.CriteriaChanged += OnCriteriaChanged;
            }
        };
    }

    public void FocusSearch()
    {
        SearchBox.Focus();
        SearchBox.SelectAll();
    }

    /// <summary>Ctrl+Z dans la liste : annule le dernier déplacement (les champs de saisie gardent le leur).</summary>
    private void OnRowsKeyDown(object? sender, KeyEventArgs e)
    {
        if (e is { Key: Key.Z, KeyModifiers: KeyModifiers.Control } && catalog?.Order.UndoCommand.CanExecute(null) == true)
        {
            catalog.Order.UndoCommand.Execute(null);
            e.Handled = true;
        }
    }

    /// <summary>Après la mise en page : la sélection conservée ferait sinon défiler la liste.</summary>
    private void OnCriteriaChanged(object? sender, EventArgs e) => Dispatcher.UIThread.Post(
        () => Rows.FindDescendantOfType<ScrollViewer>()?.ScrollToHome(),
        DispatcherPriority.Background);

    /// <summary>
    /// Ligne visible et active, pour enchaîner les Alt+↑ / Alt+↓. Même priorité que
    /// le retour en haut de liste, qui la précède quand les filtres sont effacés.
    /// </summary>
    private void OnRowRevealed(object? sender, CatalogRowViewModel row) => Dispatcher.UIThread.Post(
        () =>
        {
            Rows.ScrollIntoView(row);
            Rows.ContainerFromItem(row)?.Focus();
        },
        DispatcherPriority.Background);
}
