using Avalonia.Controls;
using WebsiteContentManager.Desktop.ViewModels;

namespace WebsiteContentManager.Desktop.Views;

/// <summary>Contenu du menu « Réglages ».</summary>
public sealed partial class SettingsView : UserControl
{
    public SettingsView()
    {
        InitializeComponent();
        // À chaque ouverture du menu ; avant « Loaded », ses données ne sont pas encore rattachées.
        Loaded += (_, _) =>
        {
            (DataContext as SettingsViewModel)?.Open();
            KeyBox.Focus();
        };
    }
}
