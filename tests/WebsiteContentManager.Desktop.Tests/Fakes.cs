using System.Threading.Channels;
using WebsiteContentManager.Application.Abstractions;
using WebsiteContentManager.Application.Editing;
using WebsiteContentManager.Desktop.Services;
using WebsiteContentManager.Domain.Affaires;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Desktop.Tests;

/// <summary>Site simulé : catalogue en mémoire, ordre et dernier contenu enregistrés.</summary>
internal sealed class FakeWebsite : IWebsiteGateway
{
    public IReadOnlyList<string>? SavedOrder { get; private set; }
    public IReadOnlyList<string>? PreviousOrder { get; private set; }
    public string? Failure { get; set; }

    public Task ReorderProjectsAsync(IReadOnlyList<string> slugs, IReadOnlyList<string> previousSlugs, CancellationToken cancellationToken)
    {
        if (Failure is not null)
        {
            throw new InvalidOperationException(Failure);
        }

        SavedOrder = [.. slugs];
        PreviousOrder = [.. previousSlugs];
        return Task.CompletedTask;
    }

    public WebsiteCatalog Catalog { get; set; } = new([], [], []);
    public int CatalogReads { get; private set; }
    public ProjectContent? LastContent { get; private set; }

    public Task<WebsiteCatalog> GetCatalogAsync(CancellationToken cancellationToken)
    {
        CatalogReads++;
        return Task.FromResult(Catalog);
    }

    /// <summary>Appelé pendant la création : le site l'annonce avant de répondre.</summary>
    public Func<WebProject, Task>? OnCreated { get; set; }

    public async Task<WebProject> CreateProjectAsync(ProjectContent content, AffaireCode? affaireCode, int position, CancellationToken cancellationToken)
    {
        LastContent = content;
        var project = new WebProject("nouveau-projet", position, affaireCode, "https://site/projet/nouveau-projet/", content) { Id = 100 };
        Catalog = Catalog with { Projects = [project, .. Catalog.Projects.Select(other => other with { Position = other.Position + 1 })], Version = "apres-creation" };
        if (OnCreated is not null)
        {
            await OnCreated(project);
        }

        return project;
    }

    public Task<WebProject> UpdateProjectAsync(string slug, ProjectContent content, CancellationToken cancellationToken)
    {
        LastContent = content;
        return Task.FromResult(Catalog.Projects.Single(project => project.Slug == slug) with { Content = content });
    }

    public Task<WebProject> LinkAffaireAsync(string slug, AffaireCode? affaireCode, CancellationToken cancellationToken) => throw new NotSupportedException();

    private int uploads;

    public Task<ImageRef> UploadImageAsync(byte[] jpeg, CancellationToken cancellationToken)
    {
        var name = $"envoi-{Interlocked.Increment(ref uploads)}";
        return Task.FromResult(new ImageRef(name, $"https://site/{name}.jpg"));
    }

    public Task DiscardImageAsync(ImageRef image, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<byte[]> DownloadImageAsync(ImageRef image, CancellationToken cancellationToken) => throw new NotSupportedException();
}

/// <summary>Annonces du site, envoyées à la demande du test.</summary>
internal sealed class FakeWebsiteEvents : IWebsiteEvents
{
    private readonly Channel<WebsiteChange> changes = Channel.CreateUnbounded<WebsiteChange>();

    public void Announce(string version, WebsiteContent content = WebsiteContent.Projects) =>
        changes.Writer.TryWrite(new WebsiteChange(content, version));

    /// <summary>Connexions ouvertes depuis le début.</summary>
    public int Connections { get; private set; }

    public IAsyncEnumerable<WebsiteChange> ListenAsync(CancellationToken cancellationToken)
    {
        Connections++;
        return changes.Reader.ReadAllAsync(cancellationToken);
    }
}

/// <summary>Diaporama simulé : le site refuse un enregistrement fait sur une ancienne version.</summary>
internal sealed class FakeHomeCarousel : IHomeCarouselGateway
{
    private int uploads;

    public HomeCarousel Carousel { get; set; } = new(true, [], 12, "d0", "https://site/");
    public string? Failure { get; set; }
    public int Reads { get; private set; }

    public Task<HomeCarousel> GetCarouselAsync(CancellationToken cancellationToken)
    {
        Reads++;
        return Failure is null ? Task.FromResult(Carousel) : throw new InvalidOperationException(Failure);
    }

    public Task<HomeCarousel> SaveCarouselAsync(bool isVisible, IReadOnlyList<HomeSlide> slides, string previousVersion, CancellationToken cancellationToken)
    {
        if (previousVersion != Carousel.Version)
        {
            throw new InvalidOperationException("Le diaporama a été modifié entre-temps.");
        }

        Carousel = Carousel with { IsVisible = isVisible, Slides = slides, Version = previousVersion + "+" };
        return Task.FromResult(Carousel);
    }

    public Task<ImageRef> UploadSlideImageAsync(byte[] jpeg, CancellationToken cancellationToken)
    {
        var name = $"diapo-{Interlocked.Increment(ref uploads)}";
        return Task.FromResult(new ImageRef(name, $"https://site/{name}.jpg"));
    }

    public Task DiscardSlideImageAsync(ImageRef image, CancellationToken cancellationToken) => Task.CompletedTask;
}

internal sealed class FakeWebsiteKey : IWebsiteKey
{
    public string? Key { get; private set; }
    public string? Failure { get; set; }

    public WebsiteKeyOrigin Origin => Key is null ? WebsiteKeyOrigin.Configuration : WebsiteKeyOrigin.User;
    public string? Ending => null;
    public bool CanRestore => Key is not null;

    public Task ChangeAsync(string key, CancellationToken cancellationToken)
    {
        Key = Failure is null ? key : throw new InvalidOperationException(Failure);
        return Task.CompletedTask;
    }

    public void Restore() => Key = null;
}

internal sealed class FakeAffaires : IAffaireReader
{
    public IReadOnlyList<Affaire> Affaires { get; set; } = [];

    public Task<IReadOnlyList<Affaire>> ReadAllAsync(CancellationToken cancellationToken) => Task.FromResult(Affaires);
}

internal sealed class FakePhotos : IPhotoLibrary
{
    public IReadOnlyList<LocalPhoto> Photos { get; set; } = [];

    public string? FindPhotoFolder(Affaire affaire) => null;

    public Task<IReadOnlyList<LocalPhoto>> FindPhotosAsync(Affaire affaire, CancellationToken cancellationToken) =>
        Task.FromResult(Photos);
}

/// <summary>Images vides : ces tests ne portent pas sur les aperçus.</summary>
internal sealed class NoImages : IImageReader, IImageProcessor
{
    public Task<byte[]> ReadAsync(DraftImage image, CancellationToken cancellationToken) => Task.FromResult<byte[]>([]);

    public byte[] Shrink(byte[] source, int maxSide) => source;

    public byte[] CropToFill(byte[] source, CropSize size) => source;
}

internal sealed class FakeUserInteraction : IUserInteraction
{
    public int? Number { get; set; }
    public IReadOnlyList<string> Images { get; set; } = [];

    public Task<bool> ConfirmAsync(string title, string message, string confirmLabel) => Task.FromResult(true);

    public Task<int?> AskNumberAsync(string title, string message, int value, int minimum, int maximum, string confirmLabel) => Task.FromResult(Number);

    public Task<IReadOnlyList<string>> PickImagesAsync(string? startFolder) => Task.FromResult(Images);

    public string? OpenedUrl { get; private set; }

    public void OpenUrl(string url) => OpenedUrl = url;

    public void OpenFolder(string path)
    {
    }
}
