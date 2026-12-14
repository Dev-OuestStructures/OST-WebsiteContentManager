using WebsiteContentManager.Application.Editing;

namespace WebsiteContentManager.Application.Abstractions;

/// <summary>Lecture du contenu d'une image du brouillon (fichier local ou image en ligne).</summary>
public interface IImageReader
{
    Task<byte[]> ReadAsync(DraftImage image, CancellationToken cancellationToken);
}
