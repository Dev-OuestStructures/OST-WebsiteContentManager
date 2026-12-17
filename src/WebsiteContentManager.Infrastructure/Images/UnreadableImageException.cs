namespace WebsiteContentManager.Infrastructure.Images;

/// <summary>Image illisible (format non pris en charge ou fichier abîmé).</summary>
public sealed class UnreadableImageException(string message) : Exception(message)
{
}
