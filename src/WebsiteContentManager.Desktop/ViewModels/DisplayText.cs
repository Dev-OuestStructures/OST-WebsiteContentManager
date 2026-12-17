using WebsiteContentManager.Domain.Catalog;

namespace WebsiteContentManager.Desktop.ViewModels;

/// <summary>Textes affichés de la même façon dans plusieurs écrans.</summary>
internal static class DisplayText
{
    private const string Separator = "  ·  ";

    /// <summary>« 21-045  ·  Rennes  ·  2021 » : les parties vides sont omises.</summary>
    public static string JoinParts(params string?[] parts) =>
        string.Join(Separator, parts.Where(part => !string.IsNullOrEmpty(part)));

    /// <summary>« Présentation bonne ».</summary>
    public static string RatingLabel(PresentabilityLevel rating) =>
        $"Présentation {rating.Label().ToLowerInvariant()}";
}
