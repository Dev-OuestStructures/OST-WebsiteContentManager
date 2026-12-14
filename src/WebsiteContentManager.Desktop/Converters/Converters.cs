using Avalonia.Data.Converters;
using Avalonia.Media;
using WebsiteContentManager.Domain.Catalog;

namespace WebsiteContentManager.Desktop.Converters;

/// <summary>Couleurs de l'interface associées aux états métier (les vues-modèles restent sans couleur).</summary>
public static class Converters
{
    /// <summary>Note de présentation → couleur de pastille (du rouge au vert, lisible en texte blanc).</summary>
    public static readonly IValueConverter RatingBrush = new FuncValueConverter<PresentabilityLevel, IBrush>(level => level switch
    {
        PresentabilityLevel.Nulle => Brush("#8B1E1E"),
        PresentabilityLevel.Mauvaise => Brush("#C65300"),
        PresentabilityLevel.Moyenne => Brush("#A67C00"),
        PresentabilityLevel.Bonne => Brush("#5B8C2A"),
        _ => Brush("#1E7D32"),
    });

    /// <summary>Situation sur le site → couleur de pastille.</summary>
    public static readonly IValueConverter StatusBrush = new FuncValueConverter<WebStatus, IBrush>(status => status switch
    {
        WebStatus.Online => Brush("#0086CB"),
        WebStatus.Hidden => Brush("#6B7280"),
        _ => Brush("#B8C0CC"),
    });

    private static SolidColorBrush Brush(string color) => new(Color.Parse(color));
}
