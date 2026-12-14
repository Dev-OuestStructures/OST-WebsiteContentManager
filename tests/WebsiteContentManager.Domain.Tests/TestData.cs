using WebsiteContentManager.Domain.Affaires;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Domain.Tests;

/// <summary>Jeux de données lisibles pour les tests.</summary>
internal static class TestData
{
    public static Affaire Affaire(
        string code = "21-407",
        string name = "Collège Public",
        string? city = "MELESSE",
        int year = 2021,
        LegacyWebContent? legacy = null) => new()
    {
        Code = AffaireCode.Parse(code),
        Kind = code.StartsWith('P') ? AffaireKind.Conception : AffaireKind.Execution,
        DatabaseId = 1,
        Name = name,
        City = city,
        Year = year,
        LegacyContent = legacy,
    };

    public static LegacyWebContent Legacy(string? title = null, string? description = null, params int[] partnerIds) =>
        new(title, description, Mission: null, Displayed: true, Featured: false, partnerIds.ToHashSet());

    public static WebProject Project(string title, int year = 2021, int position = 0, AffaireCode? code = null, int galleryCount = 0) =>
        new(
            Slug: title.ToLowerInvariant().Replace(' ', '-'),
            Position: position,
            AffaireCode: code,
            PageUrl: "https://poc.ouest-structures.com/projet/x/",
            Content: new ProjectContent
            {
                Title = title,
                Year = year,
                Published = true,
                Thumbnail = new ImageRef("/uploads/projects/t.jpg", "https://poc.ouest-structures.com/uploads/projects/t.jpg"),
                Gallery = Enumerable.Range(0, galleryCount).Select(i => new ImageRef($"g{i}", $"https://x/g{i}.jpg")).ToList(),
            });
}
