namespace WebsiteContentManager.Application.Editing;

/// <summary>
/// Formats de photo acceptés, partout dans l'application : glisser-déposer,
/// sélecteur de fichiers et dossier de l'affaire sur le NAS.
/// </summary>
public static class ImageFormats
{
    /// <summary>Extensions reconnues, point compris (« .jpg »).</summary>
    public static IReadOnlyList<string> Extensions { get; } = [".jpg", ".jpeg", ".png", ".webp", ".bmp"];

    private static readonly HashSet<string> KnownExtensions = new(Extensions, StringComparer.OrdinalIgnoreCase);

    /// <summary>Le fichier a l'extension d'une photo acceptée (sans regarder son contenu).</summary>
    public static bool IsImage(string path) => KnownExtensions.Contains(Path.GetExtension(path));
}
