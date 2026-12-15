namespace WebsiteContentManager.Desktop.Services;

/// <summary>Fichiers acceptés comme photos.</summary>
public static class ImageFiles
{
    private static readonly HashSet<string> Extensions =
        new(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png", ".webp", ".bmp" };

    public static bool IsImage(string path) => Extensions.Contains(Path.GetExtension(path));
}
