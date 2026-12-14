using SkiaSharp;
using WebsiteContentManager.Application.Abstractions;
using WebsiteContentManager.Infrastructure.Images;

namespace WebsiteContentManager.Infrastructure.Tests;

public sealed class SkiaImageProcessorTests
{
    private readonly SkiaImageProcessor processor = new();

    private static byte[] Png(int width, int height)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(SKColors.SteelBlue);
        using var data = SKImage.FromBitmap(bitmap).Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    private static SKSizeI SizeOf(byte[] jpeg)
    {
        using var bitmap = SKBitmap.Decode(jpeg);
        return new SKSizeI(bitmap.Width, bitmap.Height);
    }

    [Fact]
    public void Reduit_le_plus_grand_cote_sans_deformer()
    {
        Assert.Equal(new SKSizeI(400, 200), SizeOf(processor.Shrink(Png(1600, 800), 400)));
        Assert.Equal(new SKSizeI(300, 150), SizeOf(processor.Shrink(Png(300, 150), 400))); // jamais agrandie
    }

    [Fact]
    public void Recadre_au_format_demande() =>
        Assert.Equal(new SKSizeI(654, 542), SizeOf(processor.CropToFill(Png(3000, 1000), new CropSize(654, 542))));

    [Fact]
    public void Refuse_un_fichier_qui_n_est_pas_une_image() =>
        Assert.Throws<UnreadableImageException>(() => processor.Shrink([1, 2, 3], 100));
}
