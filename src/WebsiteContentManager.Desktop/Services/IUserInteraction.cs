namespace WebsiteContentManager.Desktop.Services;

/// <summary>Interactions avec l'utilisateur et le système, isolées pour garder les vues-modèles testables.</summary>
public interface IUserInteraction
{
    Task<bool> ConfirmAsync(string title, string message, string confirmLabel);

    /// <summary>Saisie d'un nombre entier ; null si l'utilisateur annule.</summary>
    Task<int?> AskNumberAsync(string title, string message, int value, int minimum, int maximum, string confirmLabel);

    /// <summary>Choix de fichiers images ; liste vide si l'utilisateur annule.</summary>
    Task<IReadOnlyList<string>> PickImagesAsync(string? startFolder);

    void OpenUrl(string url);

    void OpenFolder(string path);
}
