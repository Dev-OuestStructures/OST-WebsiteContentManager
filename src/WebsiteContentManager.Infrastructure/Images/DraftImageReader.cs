using WebsiteContentManager.Application.Abstractions;
using WebsiteContentManager.Application.Editing;

namespace WebsiteContentManager.Infrastructure.Images;

/// <summary>Contenu d'une image du brouillon : fichier local (NAS, glisser-déposer) ou image du site.</summary>
internal sealed class DraftImageReader(IWebsiteGateway website) : IImageReader
{
    public Task<byte[]> ReadAsync(DraftImage image, CancellationToken cancellationToken) => image switch
    {
        DraftImage.Local local => File.ReadAllBytesAsync(local.Path, cancellationToken),
        DraftImage.Online online => website.DownloadImageAsync(online.Image, cancellationToken),
        _ => throw new NotSupportedException(image.GetType().Name),
    };
}
