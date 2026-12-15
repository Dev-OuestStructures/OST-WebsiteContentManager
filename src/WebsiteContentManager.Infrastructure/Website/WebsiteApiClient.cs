using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using WebsiteContentManager.Application.Abstractions;
using WebsiteContentManager.Domain.Affaires;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Infrastructure.Website;

/// <summary>
/// Client de l'API de contenu du site (/api/v1). Le jeton n'est joint
/// qu'aux appels de l'API : jamais aux téléchargements d'images, qui
/// peuvent venir d'un autre domaine (médias du site historique).
/// </summary>
internal sealed class WebsiteApiClient(HttpClient http, WebsiteOptions options) : IWebsiteGateway
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<WebsiteCatalog> GetCatalogAsync(CancellationToken cancellationToken)
    {
        var dto = await Send<CatalogDto>(HttpMethod.Get, "api/v1/projets", null, cancellationToken).ConfigureAwait(false);
        return ProjectMapper.ToDomain(dto, options.BaseUrl);
    }

    public async Task<WebProject> CreateProjectAsync(ProjectContent content, AffaireCode? affaireCode, int position, CancellationToken cancellationToken)
    {
        var body = JsonContent.Create(new CreateProjectRequest(ProjectMapper.ToPayload(content, slug: null), affaireCode?.Value, position), options: Json);
        var dto = await Send<ProjectDto>(HttpMethod.Post, "api/v1/projets", body, cancellationToken).ConfigureAwait(false);
        return ProjectMapper.ToDomain(dto, options.BaseUrl);
    }

    public async Task<WebProject> UpdateProjectAsync(string slug, ProjectContent content, CancellationToken cancellationToken)
    {
        var body = JsonContent.Create(new UpdateProjectRequest(ProjectMapper.ToPayload(content, slug)), options: Json);
        var dto = await Send<ProjectDto>(HttpMethod.Put, $"api/v1/projets/{Uri.EscapeDataString(slug)}", body, cancellationToken).ConfigureAwait(false);
        return ProjectMapper.ToDomain(dto, options.BaseUrl);
    }

    public async Task<WebProject> LinkAffaireAsync(string slug, AffaireCode? affaireCode, CancellationToken cancellationToken)
    {
        var body = JsonContent.Create(new LinkAffaireRequest(affaireCode?.Value), options: Json);
        var dto = await Send<ProjectDto>(HttpMethod.Put, $"api/v1/projets/{Uri.EscapeDataString(slug)}/affaire", body, cancellationToken).ConfigureAwait(false);
        return ProjectMapper.ToDomain(dto, options.BaseUrl);
    }

    public async Task ReorderProjectsAsync(IReadOnlyList<string> slugs, IReadOnlyList<string> previousSlugs, CancellationToken cancellationToken)
    {
        var body = JsonContent.Create(new ReorderProjectsRequest(slugs, previousSlugs), options: Json);
        using var request = ApiRequest(HttpMethod.Put, "api/v1/projets/ordre", body);
        using var response = await http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            // Route absente : la version en ligne du site est antérieure à cette fonction.
            throw new WebsiteApiException(response.StatusCode, "La version en ligne du site ne permet pas encore de changer l'ordre : elle doit être mise à jour.");
        }

        await EnsureSuccess(response, cancellationToken).ConfigureAwait(false);
    }

    public async Task<ImageRef> UploadImageAsync(byte[] jpeg, CancellationToken cancellationToken)
    {
        var file = new ByteArrayContent(jpeg);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        var form = new MultipartFormDataContent { { file, "image", "image.jpg" } };
        var dto = await Send<UploadedImageDto>(HttpMethod.Post, "api/v1/images", form, cancellationToken).ConfigureAwait(false);
        return new ImageRef(dto.Ref, new Uri(options.BaseUrl, dto.Url).ToString());
    }

    public async Task DiscardImageAsync(ImageRef image, CancellationToken cancellationToken)
    {
        using var request = ApiRequest(HttpMethod.Delete, $"api/v1/images?ref={Uri.EscapeDataString(image.Ref)}", null);
        using var response = await http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        await EnsureSuccess(response, cancellationToken).ConfigureAwait(false);
    }

    public Task<byte[]> DownloadImageAsync(ImageRef image, CancellationToken cancellationToken) =>
        http.GetByteArrayAsync(new Uri(options.BaseUrl, image.Url), cancellationToken);

    private async Task<T> Send<T>(HttpMethod method, string path, HttpContent? content, CancellationToken cancellationToken)
    {
        using var request = ApiRequest(method, path, content);
        using var response = await http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        await EnsureSuccess(response, cancellationToken).ConfigureAwait(false);
        return await response.Content.ReadFromJsonAsync<T>(Json, cancellationToken).ConfigureAwait(false)
               ?? throw new WebsiteApiException(response.StatusCode, "Réponse vide du site.");
    }

    private HttpRequestMessage ApiRequest(HttpMethod method, string path, HttpContent? content)
    {
        if (string.IsNullOrWhiteSpace(options.ApiToken))
        {
            throw new InvalidOperationException("Jeton d'API absent : renseignez Website:ApiToken dans appsettings.Local.json.");
        }

        var request = new HttpRequestMessage(method, new Uri(options.BaseUrl, path)) { Content = content };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiToken);
        return request;
    }

    private static async Task EnsureSuccess(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var message = await ReadMessage(response, cancellationToken).ConfigureAwait(false);
        throw new WebsiteApiException(response.StatusCode, response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => "Le site refuse le jeton d'API : vérifiez Website:ApiToken.",
            HttpStatusCode.ServiceUnavailable => message ?? "L'API du site est désactivée.",
            _ => message ?? $"Le site a répondu {(int)response.StatusCode} ({response.ReasonPhrase}).",
        });
    }

    private static async Task<string?> ReadMessage(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            var error = await response.Content.ReadFromJsonAsync<ErrorDto>(Json, cancellationToken).ConfigureAwait(false);
            return error?.Message;
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            return null;
        }
    }
}
