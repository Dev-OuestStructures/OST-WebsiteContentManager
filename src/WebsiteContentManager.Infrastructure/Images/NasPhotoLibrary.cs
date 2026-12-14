using WebsiteContentManager.Application.Abstractions;
using WebsiteContentManager.Domain.Affaires;

namespace WebsiteContentManager.Infrastructure.Images;

/// <summary>
/// Photos des affaires sur le NAS, rangées comme le fait OST-Gestion
/// (Etude.FindPhotoPathOnNAS) :
/// <c>{racine}\Executions\{année}…\{numéro}…\photo…\</c>.
/// </summary>
internal sealed class NasPhotoLibrary(PhotoOptions options) : IPhotoLibrary
{
    private static readonly HashSet<string> ImageExtensions =
        new(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png", ".webp", ".bmp" };

    public string? FindPhotoFolder(Affaire affaire)
    {
        var kindFolder = Path.Combine(options.AffairesRoot, affaire.Kind == AffaireKind.Execution ? "Executions" : "Conceptions");
        if (!Directory.Exists(kindFolder))
        {
            return null;
        }

        var yearFolder = FirstFolder(kindFolder, $"{affaire.Year}*");
        var affaireFolder = yearFolder is null ? null : FirstFolder(yearFolder, $"{affaire.Code}*");
        var photoFolder = affaireFolder is null ? null : FirstFolder(affaireFolder, "photo*");
        return photoFolder ?? affaireFolder ?? yearFolder ?? kindFolder;
    }

    public Task<IReadOnlyList<LocalPhoto>> FindPhotosAsync(Affaire affaire, CancellationToken cancellationToken) =>
        Task.Run<IReadOnlyList<LocalPhoto>>(() => ListPhotos(affaire, cancellationToken), cancellationToken);

    private List<LocalPhoto> ListPhotos(Affaire affaire, CancellationToken cancellationToken)
    {
        var folder = FindPhotoFolder(affaire);
        // Pas de dossier photos propre à l'affaire : ne pas lister tout le NAS.
        if (folder is null || !Path.GetFileName(folder).StartsWith("photo", StringComparison.OrdinalIgnoreCase))
        {
            return [];
        }

        var photos = new List<LocalPhoto>();
        var enumeration = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, MaxRecursionDepth = 4 };
        foreach (var file in new DirectoryInfo(folder).EnumerateFiles("*", enumeration))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!ImageExtensions.Contains(file.Extension))
            {
                continue;
            }

            var relativeFolder = Path.GetRelativePath(folder, file.DirectoryName ?? folder);
            photos.Add(new LocalPhoto(file.FullName, relativeFolder == "." ? string.Empty : relativeFolder, file.LastWriteTime));
            if (photos.Count >= options.MaxPhotos)
            {
                break;
            }
        }

        return photos
            .OrderBy(photo => photo.Folder, StringComparer.CurrentCultureIgnoreCase)
            .ThenByDescending(photo => photo.ModifiedAt)
            .ToList();
    }

    private static string? FirstFolder(string parent, string pattern)
    {
        try
        {
            return Directory.EnumerateDirectories(parent, pattern).Order(StringComparer.OrdinalIgnoreCase).FirstOrDefault();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
