using WebsiteContentManager.Infrastructure.Website;

namespace WebsiteContentManager.Infrastructure.Tests;

public sealed class ProjectMapperTests
{
    private static readonly Uri Site = new("https://poc.ouest-structures.com/");

    private static ProjectDto Dto(string? affaireCode) => new(
        "college", "Collège", false, true, 2021, "EXE", null, "Texte",
        "/uploads/projects/t.jpg", null, ["2021/03/a.jpg"], ["types"], [], ["Atelier A"], [], [],
        new GeoPointDto(48.2, -1.7), affaireCode, 4, "/projet/college/",
        new ImageUrlsDto("/uploads/projects/t.jpg", null, ["https://www.ouest-structures.com/wp-content/uploads/2021/03/a.jpg"]));

    [Fact]
    public void Convertit_un_projet_avec_des_adresses_absolues()
    {
        var project = ProjectMapper.ToDomain(Dto("21-407"), Site);

        Assert.Equal("21-407", project.AffaireCode?.Value);
        Assert.Equal("https://poc.ouest-structures.com/projet/college/", project.PageUrl);
        // Site trop ancien : pas d'aperçu.
        Assert.Null(project.PreviewUrl);
        Assert.Equal(
            "https://poc.ouest-structures.com/admin/projets/college/apercu",
            ProjectMapper.ToDomain(Dto("21-407") with { PreviewUrl = "/admin/projets/college/apercu" }, Site).PreviewUrl);
        Assert.Equal("https://poc.ouest-structures.com/uploads/projects/t.jpg", project.Content.Thumbnail.Url);
        Assert.Equal("2021/03/a.jpg", project.Content.Gallery[0].Ref);
        Assert.StartsWith("https://www.ouest-structures.com/", project.Content.Gallery[0].Url);
    }

    [Fact]
    public void Un_numero_d_affaire_illisible_laisse_le_projet_non_relie() =>
        Assert.Null(ProjectMapper.ToDomain(Dto("n'importe quoi"), Site).AffaireCode);

    [Fact]
    public void L_aller_retour_conserve_les_references_d_images()
    {
        var content = ProjectMapper.ToDomain(Dto(null), Site).Content;
        var payload = ProjectMapper.ToPayload(content, "college");

        Assert.Equal("/uploads/projects/t.jpg", payload.Thumbnail);
        Assert.Equal(new[] { "2021/03/a.jpg" }, payload.Gallery);
        Assert.Equal(48.2, payload.Location?.Lat);
    }
}
