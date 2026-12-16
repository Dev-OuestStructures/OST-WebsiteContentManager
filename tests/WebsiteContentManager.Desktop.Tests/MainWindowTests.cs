using WebsiteContentManager.Application.Catalog;
using WebsiteContentManager.Application.Editing;
using WebsiteContentManager.Application.Home;
using WebsiteContentManager.Application.Matching;
using WebsiteContentManager.Desktop.Services;
using WebsiteContentManager.Desktop.ViewModels;
using WebsiteContentManager.Domain.Affaires;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Desktop.Tests;

/// <summary>Fenêtre principale branchée sur une base et un site simulés.</summary>
public abstract class MainWindowTests
{
    private protected static readonly Affaire College = new()
    {
        Code = AffaireCode.Parse("21-407"),
        Kind = AffaireKind.Execution,
        DatabaseId = 1,
        Name = "Collège Public",
        City = "MELESSE",
        Year = 2010,
    };

    private protected readonly FakeAffaires affaires = new() { Affaires = [College] };
    private protected readonly FakeWebsite website = new();
    private protected readonly FakeHomeCarousel home = new();
    private protected readonly FakeWebsiteEvents events = new();
    private protected readonly FakeWebsiteKey websiteKey = new();
    private protected readonly FakeUserInteraction userInteraction = new();
    private protected readonly MainWindowViewModel main;

    protected MainWindowTests()
    {
        var images = new NoImages();
        var previews = new ImagePreviewLoader(images, images);
        var photos = new FakePhotos();
        var catalog = new CatalogViewModel(new SiteOrderViewModel(website), previews, userInteraction);
        main = new MainWindowViewModel(
            new CatalogLoader(affaires, website),
            new WebsiteWatcher(events),
            new EditorFactory(new ProjectPublisher(website, images, images), photos, previews, userInteraction),
            catalog,
            new CarouselViewModel(home, new CarouselPublisher(home, images, images), catalog, previews, photos, userInteraction),
            new MatchingViewModel(new MatchingService(website)),
            new SettingsViewModel(websiteKey),
            new Appearance(Path.Combine(Path.GetTempPath(), "ost-affichage-absent.json")),
            userInteraction);
        Online("v1", Project(1, "a"), Project(2, "b"));
    }

    private protected Task Load() => main.LoadCommand.ExecuteAsync(null);

    private protected void Online(string version, params WebProject[] projects) => website.Catalog =
        new WebsiteCatalog([], [], projects.Select((project, index) => project with { Position = index }).ToList()) { Version = version };

    private protected CatalogRowViewModel Row(string slug) => main.Catalog.AllRows.Single(row => row.Slug == slug);

    private protected ProjectEditorViewModel Open(string slug)
    {
        main.Catalog.SelectedRow = Row(slug);
        return main.Editor!;
    }

    private protected static async Task Until(Func<bool> condition)
    {
        var limit = DateTime.UtcNow.AddSeconds(5);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < limit, "Délai dépassé.");
            await Task.Delay(10);
        }
    }

    private protected static WebProject Project(int id, string slug, string? title = null, string[]? gallery = null) => new(
        slug, 0, null, $"https://site/projet/{slug}/",
        new ProjectContent
        {
            Title = title ?? $"Projet {id}",
            Year = 2020,
            Published = true,
            Thumbnail = new ImageRef("t", "https://site/t.jpg"),
            Gallery = (gallery ?? []).Select(name => new ImageRef(name, $"https://site/{name}.jpg")).ToList(),
        })
    {
        Id = id,
    };
}
