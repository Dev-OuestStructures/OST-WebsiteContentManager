using WebsiteContentManager.Application.Abstractions;
using WebsiteContentManager.Application.Editing;
using WebsiteContentManager.Desktop.Services;
using WebsiteContentManager.Domain.Affaires;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Desktop.Tests;

/// <summary>Site simulé : seul l'ordre des projets est utilisé par ces tests.</summary>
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

    public Task<WebsiteCatalog> GetCatalogAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<WebProject> CreateProjectAsync(ProjectContent content, AffaireCode? affaireCode, int position, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<WebProject> UpdateProjectAsync(string slug, ProjectContent content, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<WebProject> LinkAffaireAsync(string slug, AffaireCode? affaireCode, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<ImageRef> UploadImageAsync(byte[] jpeg, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task DiscardImageAsync(ImageRef image, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<byte[]> DownloadImageAsync(ImageRef image, CancellationToken cancellationToken) => throw new NotSupportedException();
}

/// <summary>Aucune image : ces tests ne portent pas sur les aperçus.</summary>
internal sealed class NoImages : IImageReader, IImageProcessor
{
    public Task<byte[]> ReadAsync(DraftImage image, CancellationToken cancellationToken) => throw new NotSupportedException();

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
