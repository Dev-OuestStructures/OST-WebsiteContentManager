using WebsiteContentManager.Application.Abstractions;
using WebsiteContentManager.Application.Editing;
using WebsiteContentManager.Domain.Affaires;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Application.Tests;

/// <summary>Site simulé : enregistre les appels, peut échouer à la demande.</summary>
internal sealed class FakeWebsite : IWebsiteGateway
{
    private int nextImage;

    public List<ImageRef> Uploaded { get; } = [];
    public List<ImageRef> Discarded { get; } = [];
    public ProjectContent? LastContent { get; private set; }
    public AffaireCode? LastAffaireCode { get; private set; }
    public string? LastUpdatedSlug { get; private set; }
    public bool FailOnSave { get; set; }

    public Task<WebsiteCatalog> GetCatalogAsync(CancellationToken cancellationToken) =>
        Task.FromResult(new WebsiteCatalog([], [], []));

    public Task<WebProject> CreateProjectAsync(ProjectContent content, AffaireCode? affaireCode, int position, CancellationToken cancellationToken)
    {
        LastAffaireCode = affaireCode;
        return Save("nouveau", content, affaireCode);
    }

    public Task<WebProject> UpdateProjectAsync(string slug, ProjectContent content, CancellationToken cancellationToken)
    {
        LastUpdatedSlug = slug;
        return Save(slug, content, null);
    }

    public Task<WebProject> LinkAffaireAsync(string slug, AffaireCode? affaireCode, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task ReorderProjectsAsync(IReadOnlyList<string> slugs, IReadOnlyList<string> previousSlugs, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<ImageRef> UploadImageAsync(byte[] jpeg, CancellationToken cancellationToken)
    {
        var image = new ImageRef($"/uploads/projects/{Interlocked.Increment(ref nextImage)}.jpg", "https://site/x.jpg");
        lock (Uploaded)
        {
            Uploaded.Add(image);
        }

        return Task.FromResult(image);
    }

    public Task DiscardImageAsync(ImageRef image, CancellationToken cancellationToken)
    {
        Discarded.Add(image);
        return Task.CompletedTask;
    }

    public Task<byte[]> DownloadImageAsync(ImageRef image, CancellationToken cancellationToken) => Task.FromResult(new byte[] { 1 });

    private Task<WebProject> Save(string slug, ProjectContent content, AffaireCode? code)
    {
        if (FailOnSave)
        {
            throw new InvalidOperationException("Le site est en panne.");
        }

        LastContent = content;
        return Task.FromResult(new WebProject(slug, 0, code, "https://site/projet/x/", content));
    }
}

internal sealed class FakeImageReader : IImageReader
{
    public Task<byte[]> ReadAsync(DraftImage image, CancellationToken cancellationToken) => Task.FromResult(new byte[] { 42 });
}

/// <summary>Traitement d'image neutre : renvoie un octet distinct par opération.</summary>
internal sealed class FakeImageProcessor : IImageProcessor
{
    public byte[] Shrink(byte[] source, int maxSide) => [1];

    public byte[] CropToFill(byte[] source, CropSize size) => [2];
}
