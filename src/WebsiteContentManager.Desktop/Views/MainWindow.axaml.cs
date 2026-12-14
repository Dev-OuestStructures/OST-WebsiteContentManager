using Avalonia.Controls;
using Avalonia.Input;
using WebsiteContentManager.Desktop.ViewModels;

namespace WebsiteContentManager.Desktop.Views;

public sealed partial class MainWindow : Window
{
    private bool closeConfirmed;

    public MainWindow()
    {
        InitializeComponent();
        KeyDown += OnKeyDown;
    }

    /// <summary>Fermeture : confirmation si des fiches modifiées n'ont pas été publiées.</summary>
    protected override async void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (closeConfirmed || DataContext is not MainWindowViewModel { HasPendingChanges: true } viewModel)
        {
            return;
        }

        e.Cancel = true;
        if (await viewModel.CanCloseAsync())
        {
            closeConfirmed = true;
            Close();
        }
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.F && e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            CatalogPanel.FocusSearch();
            e.Handled = true;
        }
    }
}
