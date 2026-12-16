using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using WebsiteContentManager.Desktop.ViewModels;

namespace WebsiteContentManager.Desktop.Views;

/// <summary>
/// Contenu d'un menu « choisir une affaire ou un projet » : un clic, ou Entrée,
/// choisit la ligne et referme le menu.
/// </summary>
public sealed partial class RowPickerView : UserControl
{
    public RowPickerView()
    {
        InitializeComponent();
        SearchBox.KeyDown += OnSearchKeyDown;
        Rows.KeyDown += OnRowsKeyDown;
        Rows.Tapped += (_, e) => Pick((e.Source as Avalonia.Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true)?.DataContext);
        Alternative.Click += (_, _) =>
        {
            var picker = Picker;
            Close();
            picker?.AlternativeCommand?.Execute(null);
        };
        // À chaque ouverture du menu ; avant « Loaded », ses données ne sont pas encore rattachées.
        Loaded += (_, _) =>
        {
            Picker?.Open();
            SearchBox.Focus();
        };
        Unloaded += (_, _) => Picker?.Close();
    }

    private RowPickerViewModel? Picker => DataContext as RowPickerViewModel;

    private void OnSearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            Pick(Rows.Items.Count > 0 ? Rows.Items[0] : null);
            e.Handled = true;
        }
        else if (e.Key == Key.Down && Rows.ItemCount > 0)
        {
            Rows.SelectedIndex = 0;
            Rows.ContainerFromIndex(0)?.Focus();
            e.Handled = true;
        }
    }

    private void OnRowsKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            Pick(Rows.SelectedItem);
            e.Handled = true;
        }
    }

    private void Pick(object? item)
    {
        if (item is CatalogRowViewModel row && Picker is { } picker)
        {
            Close();
            picker.Pick(row);
        }
    }

    private void Close() => this.FindLogicalAncestorOfType<Popup>()?.Close();
}
