using WebsiteContentManager.Application.Abstractions;
using WebsiteContentManager.Domain.Affaires;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Infrastructure.Website;

/// <summary>Projets du site (/api/v1/projets) et leurs images.</summary>
internal sealed class WebsiteApiClient(WebsiteApi api) : IWebsiteGateway
{
    private const string Projects = "api/v1/projets";
    private const string Images = "api/v1/images";

    public async Task<WebsiteCatalog> GetCatalogAsync(CancellationToken cancellationToken)
    {
        var dto = await api.SendAsync<CatalogDto>(HttpMethod.Get, Projects, null, cancellationToken).ConfigureAwait(false);
        return ProjectMapper.ToDomain(dto, api.BaseUrl);
    }

    public Task<WebProject> CreateProjectAsync(ProjectContent content, AffaireCode? affaireCode, int position, CancellationToken cancellationToken) =>
        Save(HttpMethod.Post, Projects, new CreateProjectRequest(ProjectMapper.ToPayload(content, slug: null), affaireCode?.Value, position), cancellationToken);

    public Task<WebProject> UpdateProjectAsync(string slug, ProjectContent content, CancellationToken cancellationToken) =>
        Save(HttpMethod.Put, $"{Projects}/{Uri.EscapeDataString(slug)}", new UpdateProjectRequest(ProjectMapper.ToPayload(content, slug)), cancellationToken);

    public Task<WebProject> LinkAffaireAsync(string slug, AffaireCode? affaireCode, CancellationToken cancellationToken) =>
        Save(HttpMethod.Put, $"{Projects}/{Uri.EscapeDataString(slug)}/affaire", new LinkAffaireRequest(affaireCode?.Value), cancellationToken);

    public Task ReorderProjectsAsync(IReadOnlyList<string> slugs, IReadOnlyList<string> previousSlugs, CancellationToken cancellationToken) =>
        api.SendAsync(
            HttpMethod.Put, $"{Projects}/ordre", new ReorderProjectsRequest(slugs, previousSlugs), cancellationToken,
            missingRoute: "La version en ligne du site ne permet pas encore de changer l'ordre : elle doit être mise à jour.");

    public Task<ImageRef> UploadImageAsync(byte[] jpeg, CancellationToken cancellationToken) =>
        api.UploadImageAsync(Images, jpeg, cancellationToken);

    public Task DiscardImageAsync(ImageRef image, CancellationToken cancellationToken) =>
        api.DiscardImageAsync(Images, image, cancellationToken);

    public Task<byte[]> DownloadImageAsync(ImageRef image, CancellationToken cancellationToken) =>
        api.DownloadAsync(image.Url, cancellationToken);

    private async Task<WebProject> Save(HttpMethod method, string path, object body, CancellationToken cancellationToken)
    {
        var dto = await api.SendAsync<ProjectDto>(method, path, body, cancellationToken).ConfigureAwait(false);
        return ProjectMapper.ToDomain(dto, api.BaseUrl);
    }
}
