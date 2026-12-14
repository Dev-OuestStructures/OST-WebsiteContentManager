using Avalonia.Controls;

namespace WebsiteContentManager.Desktop.Views;

public sealed partial class CatalogView : UserControl
{
    public CatalogView() => InitializeComponent();

    public void FocusSearch()
    {
        SearchBox.Focus();
        SearchBox.SelectAll();
    }
}
