using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WebsiteContentManager.Application.Abstractions;

namespace WebsiteContentManager.Desktop.ViewModels;

/// <summary>Menu « Réglages » : clé d'accès au site.</summary>
public sealed partial class SettingsViewModel(IWebsiteKey websiteKey) : ObservableObject
{
    /// <summary>Le site est à relire avec la nouvelle clé.</summary>
    public event EventHandler? KeyChanged;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveKeyCommand))]
    private string newKey = string.Empty;

    [ObservableProperty]
    private string? error;

    [ObservableProperty]
    private string? confirmation;

    public string KeyStatus => websiteKey.Origin switch
    {
        WebsiteKeyOrigin.User => $"Clé enregistrée sur ce poste{Ending}.",
        WebsiteKeyOrigin.Configuration => $"Clé fournie avec l'application{Ending}.",
        _ => "Aucune clé : le site ne peut être ni lu ni modifié.",
    };

    public bool CanRestoreKey => websiteKey.CanRestore;

    private string Ending => websiteKey.Ending is { } ending ? $", qui se termine par « {ending} »" : string.Empty;

    /// <summary>À chaque ouverture du menu : ni saisie abandonnée, ni ancien message.</summary>
    public void Open()
    {
        NewKey = string.Empty;
        Error = null;
        Confirmation = null;
    }

    private bool CanSaveKey() => !string.IsNullOrWhiteSpace(NewKey);

    [RelayCommand(CanExecute = nameof(CanSaveKey))]
    private async Task SaveKeyAsync()
    {
        Error = null;
        Confirmation = null;
        try
        {
            await websiteKey.ChangeAsync(NewKey, CancellationToken.None);
            NewKey = string.Empty;
            OnKeyChanged("Clé acceptée par le site et enregistrée.");
        }
        catch (Exception exception)
        {
            Error = exception.Message;
        }
    }

    [RelayCommand]
    private void RestoreKey()
    {
        Error = null;
        Confirmation = null;
        try
        {
            websiteKey.Restore();
            OnKeyChanged("La clé fournie avec l'application est de nouveau utilisée.");
        }
        catch (Exception exception)
        {
            Error = exception.Message;
        }
    }

    private void OnKeyChanged(string message)
    {
        Confirmation = message;
        OnPropertyChanged(nameof(KeyStatus));
        OnPropertyChanged(nameof(CanRestoreKey));
        KeyChanged?.Invoke(this, EventArgs.Empty);
    }
}
