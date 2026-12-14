using WebsiteContentManager.Domain.Affaires;

namespace WebsiteContentManager.Application.Abstractions;

/// <summary>Photo trouvée dans le dossier de l'affaire sur le NAS.</summary>
/// <param name="Folder">Sous-dossier relatif au dossier photos (« béton/perspective »), vide à la racine.</param>
public sealed record LocalPhoto(string Path, string Folder, DateTime ModifiedAt);

/// <summary>Photos des affaires sur le NAS (dossier « photo… » de l'affaire).</summary>
public interface IPhotoLibrary
{
    /// <summary>Dossier photos de l'affaire ; à défaut le dossier existant le plus proche, ou null.</summary>
    string? FindPhotoFolder(Affaire affaire);

    Task<IReadOnlyList<LocalPhoto>> FindPhotosAsync(Affaire affaire, CancellationToken cancellationToken);
}
