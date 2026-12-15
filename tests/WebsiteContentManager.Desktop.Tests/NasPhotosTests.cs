using WebsiteContentManager.Application.Abstractions;
using WebsiteContentManager.Application.Editing;
using WebsiteContentManager.Desktop.Services;
using WebsiteContentManager.Desktop.ViewModels;
using WebsiteContentManager.Domain.Affaires;
using WebsiteContentManager.Domain.Catalog;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Desktop.Tests;

/// <summary>Étiquette « Dans la fiche » des photos du NAS : toujours fidèle à la galerie.</summary>
public sealed class NasPhotosTests
{
    private readonly FakeWebsite website = new();
    private readonly ProjectEditorViewModel editor;

    public NasPhotosTests()
    {
        var affaire = new Affaire
        {
            Code = AffaireCode.Parse("26-222"),
            Kind = AffaireKind.Execution,
            DatabaseId = 1,
            Name = "Féval Nord",
            Year = 2026,
        };
        var project = new WebProject("feval", 0, affaire.Code, "https://site/projet/feval/", new ProjectContent
        {
            Title = "Féval Nord",
            Year = 2026,
            Published = true,
            Thumbnail = new ImageRef("t", "https://site/t.jpg"),
        });
        website.Catalog = new WebsiteCatalog([], [], [project]);
        var images = new NoImages();
        editor = new ProjectEditorViewModel(
            new CatalogEntry(affaire, project),
            [],
            [],
            new EditorServices(
                new ProjectPublisher(website, images, images),
                new FakePhotos { Photos = [Photo("1.jpg"), Photo("2.jpg")] },
                new ImagePreviewLoader(images, images),
                new FakeUserInteraction()));
    }

    [Fact]
    public async Task Annuler_retire_l_etiquette_des_photos_ajoutees()
    {
        await editor.LoadNasPhotosCommand.ExecuteAsync(null);
        editor.AddToGallery(editor.NasPhotos[0]);
        Assert.Equal([true, false], Marks());

        editor.ResetCommand.Execute(null);

        Assert.Empty(editor.Gallery);
        Assert.Equal([false, false], Marks());
    }

    [Fact]
    public async Task Une_photo_enregistree_garde_son_etiquette_et_n_est_pas_ajoutee_deux_fois()
    {
        await editor.LoadNasPhotosCommand.ExecuteAsync(null);
        editor.AddToGallery(editor.NasPhotos[0]);
        await editor.PublishCommand.ExecuteAsync(null);

        Assert.Empty(editor.Errors);
        Assert.IsType<DraftImage.Online>(Assert.Single(editor.Gallery).Image);
        Assert.Equal([true, false], Marks());

        editor.AddToGallery(editor.NasPhotos[0]);
        editor.SetCover(editor.NasPhotos[0]);
        Assert.Single(editor.Gallery);

        // Retirée puis annulée : elle est toujours sur le site.
        editor.Remove(editor.Gallery[0]);
        Assert.Equal([false, false], Marks());
        editor.ResetCommand.Execute(null);
        Assert.Equal([true, false], Marks());
    }

    private IEnumerable<bool> Marks() => editor.NasPhotos.Select(photo => photo.IsInGallery);

    private static LocalPhoto Photo(string name) => new($@"N:\26-222\photos\{name}", string.Empty, DateTime.UnixEpoch);
}
