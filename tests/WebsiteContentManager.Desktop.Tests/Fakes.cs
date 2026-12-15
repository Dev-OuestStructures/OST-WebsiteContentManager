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

    public Task<WebProject> CreateProjectAsync(ProjectContent content, AffaireCode? affaireCode, int position, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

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
    private readonly Channel<string> versions = Channel.CreateUnbounded<string>();

    public void Announce(string version) => versions.Writer.TryWrite(version);

    public IAsyncEnumerable<string> ListenAsync(CancellationToken cancellationToken) => versions.Reader.ReadAllAsync(cancellationToken);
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

    public Task<bool> ConfirmAsync(string title, string message, string confirmLabel) => Task.FromResult(true);

    public Task<int?> AskNumberAsync(string title, string message, int value, int minimum, int maximum, string confirmLabel) => Task.FromResult(Number);

    public Task<IReadOnlyList<string>> PickImagesAsync(string? startFolder) => Task.FromResult<IReadOnlyList<string>>([]);

    public void OpenUrl(string url)
    {
    }

    public void OpenFolder(string path)
    {
    }
}
