namespace WebsiteContentManager.Application.Abstractions;

/// <summary>Taille finale d'une image recadrée (en pixels).</summary>
public readonly record struct CropSize(int Width, int Height);

/// <summary>Préparation des images avant envoi : allègement et recadrages.</summary>
public interface IImageProcessor
{
    /// <summary>Réduit l'image (plus grand côté ≤ <paramref name="maxSide"/>) et la convertit en JPEG.</summary>
    byte[] Shrink(byte[] source, int maxSide);

    /// <summary>Recadre au centre au format demandé, puis réduit à cette taille (JPEG).</summary>
    byte[] CropToFill(byte[] source, CropSize size);
}
