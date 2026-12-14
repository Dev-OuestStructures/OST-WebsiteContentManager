using WebsiteContentManager.Domain.Affaires;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Application.Tests;

internal static class TestData
{
    public static Partner Partner(int id, string name, PartnerRole role, bool isMain = true, bool allowed = true) =>
        new(id, name, role, role.Label(), isMain, allowed);

    public static Affaire Affaire(LegacyWebContent? legacy = null, params Partner[] partners) => new()
    {
        Code = AffaireCode.Parse("21-407"),
        Kind = AffaireKind.Execution,
        DatabaseId = 10,
        Name = "Collège Public",
        City = "MELESSE",
        Year = 2021,
        Cost = 12_000_000,
        InvoicedRatio = 1,
        Location = new GeoPoint(48.2, -1.7),
        Partners = partners,
        LegacyContent = legacy,
    };

    public static WebProject Project(AffaireCode? code = null, params string[] architects) => new(
        "college-melesse",
        3,
        code,
        "https://site/projet/college-melesse/",
        new ProjectContent
        {
            Title = "Collège MELESSE",
            Year = 2021,
            Published = true,
            Description = "Texte",
            Thumbnail = new ImageRef("/uploads/projects/t.jpg", "https://site/t.jpg"),
            Hero = new ImageRef("/uploads/projects/h.jpg", "https://site/h.jpg"),
            Gallery = [new ImageRef("/uploads/projects/g.jpg", "https://site/g.jpg")],
            Architects = architects,
        });
}
