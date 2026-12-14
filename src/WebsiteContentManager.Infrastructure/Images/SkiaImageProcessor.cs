using SkiaSharp;
using WebsiteContentManager.Application.Abstractions;

namespace WebsiteContentManager.Infrastructure.Images;

/// <summary>Image illisible (format non pris en charge ou fichier abîmé).</summary>
public sealed class UnreadableImageException(string message) : Exception(message)
{
}

/// <summary>
/// Préparation des images avec SkiaSharp (déjà embarqué par Avalonia) :
/// orientation des photos de téléphone respectée, décodage réduit pour les
/// grosses photos, sortie JPEG sur fond blanc.
/// </summary>
internal sealed class SkiaImageProcessor : IImageProcessor
{
    private const int JpegQuality = 85;

    public byte[] Shrink(byte[] source, int maxSide)
    {
        using var image = Decode(source, maxSide);
        var scale = Math.Min(1.0, (double)maxSide / Math.Max(image.Width, image.Height));
        var width = Math.Max(1, (int)Math.Round(image.Width * scale));
        var height = Math.Max(1, (int)Math.Round(image.Height * scale));
        return Render(image, new SKRect(0, 0, image.Width, image.Height), width, height);
    }

    public byte[] CropToFill(byte[] source, CropSize size)
    {
        using var image = Decode(source, Math.Max(size.Width, size.Height));
        var targetRatio = (double)size.Width / size.Height;
        var sourceRatio = (double)image.Width / image.Height;
        var crop = sourceRatio > targetRatio
            ? CenteredRect(image.Width, image.Height, (float)(image.Height * targetRatio), image.Height)
            : CenteredRect(image.Width, image.Height, image.Width, (float)(image.Width / targetRatio));
        return Render(image, crop, size.Width, size.Height);
    }

    private static SKRect CenteredRect(int width, int height, float cropWidth, float cropHeight)
    {
        var left = (width - cropWidth) / 2;
        var top = (height - cropHeight) / 2;
        return new SKRect(left, top, left + cropWidth, top + cropHeight);
    }

    private static byte[] Render(SKBitmap image, SKRect sourceRect, int width, int height)
    {
        using var target = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(target))
        using (var paint = new SKPaint { FilterQuality = SKFilterQuality.High, IsAntialias = true })
        {
            canvas.Clear(SKColors.White);
            canvas.DrawBitmap(image, sourceRect, new SKRect(0, 0, width, height), paint);
        }

        using var encoded = SKImage.FromBitmap(target).Encode(SKEncodedImageFormat.Jpeg, JpegQuality);
        return encoded.ToArray();
    }

    /// <summary>Décode (à résolution réduite si possible) puis redresse selon l'EXIF.</summary>
    private static SKBitmap Decode(byte[] source, int targetSide)
    {
        using var data = SKData.CreateCopy(source);
        using var codec = SKCodec.Create(data) ?? throw new UnreadableImageException("Format d'image non reconnu.");
        var bitmap = DecodeScaled(codec, targetSide) ?? throw new UnreadableImageException("Image illisible.");
        return Orient(bitmap, codec.EncodedOrigin);
    }

    /// <summary>Les JPEG se décodent directement à 1/2, 1/4 ou 1/8 : bien plus rapide pour les grosses photos.</summary>
    private static SKBitmap? DecodeScaled(SKCodec codec, int targetSide)
    {
        var longest = Math.Max(codec.Info.Width, codec.Info.Height);
        var scale = Math.Min(1f, 2f * targetSide / longest); // marge ×2 : la réduction finale garde la netteté
        var size = codec.GetScaledDimensions(scale);
        var info = new SKImageInfo(size.Width, size.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        return SKBitmap.Decode(codec, info) ?? SKBitmap.Decode(codec);
    }

    private static SKBitmap Orient(SKBitmap bitmap, SKEncodedOrigin origin)
    {
        var (degrees, swap) = origin switch
        {
            SKEncodedOrigin.BottomRight => (180f, false),
            SKEncodedOrigin.RightTop => (90f, true),
            SKEncodedOrigin.LeftBottom => (270f, true),
            _ => (0f, false),
        };
        if (degrees == 0)
        {
            return bitmap;
        }

        var rotated = swap ? new SKBitmap(bitmap.Height, bitmap.Width) : new SKBitmap(bitmap.Width, bitmap.Height);
        using (var canvas = new SKCanvas(rotated))
        {
            canvas.Translate(rotated.Width / 2f, rotated.Height / 2f);
            canvas.RotateDegrees(degrees);
            canvas.Translate(-bitmap.Width / 2f, -bitmap.Height / 2f);
            canvas.DrawBitmap(bitmap, 0, 0);
        }

        bitmap.Dispose();
        return rotated;
    }
}
