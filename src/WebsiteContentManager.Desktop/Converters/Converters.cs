using Avalonia.Data.Converters;
using Avalonia.Media;
using WebsiteContentManager.Domain.Catalog;

namespace WebsiteContentManager.Desktop.Converters;

/// <summary>
/// Couleurs des pastilles associées aux états métier : fond teinté clair et
/// texte foncé de la même teinte (les vues-modèles restent sans couleur).
/// </summary>
public static class Converters
{
    public static readonly IValueConverter RatingBackground = new FuncValueConverter<PresentabilityLevel, IBrush>(level => Brush(level switch
    {
        PresentabilityLevel.Nulle => "#FDECEC",
        PresentabilityLevel.Mauvaise => "#FFF0E5",
        PresentabilityLevel.Moyenne => "#FEF6DC",
        PresentabilityLevel.Bonne => "#EDF7E8",
        _ => "#E3F6EC",
    }));

    public static readonly IValueConverter RatingForeground = new FuncValueConverter<PresentabilityLevel, IBrush>(level => Brush(level switch
    {
        PresentabilityLevel.Nulle => "#B42318",
        PresentabilityLevel.Mauvaise => "#C2410C",
        PresentabilityLevel.Moyenne => "#A15C07",
        PresentabilityLevel.Bonne => "#3F7D20",
        _ => "#137A42",
    }));

    public static readonly IValueConverter StatusBackground = new FuncValueConverter<WebStatus, IBrush>(status => Brush(status switch
    {
        WebStatus.Online => "#E3F1FA",
        WebStatus.Hidden => "#EEF1F5",
        _ => "#F5F6F8",
    }));

    public static readonly IValueConverter StatusForeground = new FuncValueConverter<WebStatus, IBrush>(status => Brush(status switch
    {
        WebStatus.Online => "#0369A1",
        WebStatus.Hidden => "#4B5563",
        _ => "#9AA3AF",
    }));

    private static SolidColorBrush Brush(string color) => new(Color.Parse(color));
}
