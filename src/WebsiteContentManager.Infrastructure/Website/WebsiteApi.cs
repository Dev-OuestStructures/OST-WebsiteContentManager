using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Infrastructure.Website;

/// <summary>
/// Appels de l'API de contenu du site (/api/v1), communs à ses clients. Le
/// jeton n'est joint qu'à ces appels : jamais aux téléchargements d'images,
/// qui peuvent venir d'un autre domaine (médias du site historique).
/// </summary>
internal sealed class WebsiteApi(HttpClient http, WebsiteOptions options)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Uri BaseUrl => options.BaseUrl;

    /// <summary>Adresse complète d'une page ou d'une image du site.</summary>
    public string Absolute(string url) => new Uri(BaseUrl, url).ToString();

    /// <param name="body">Objet envoyé en JSON, ou contenu déjà prêt.</param>
    /// <param name="missingRoute">Message si l'adresse n'existe pas : la version en ligne du site est trop ancienne.</param>
    public async Task<T> SendAsync<T>(HttpMethod method, string path, object? body, CancellationToken cancellationToken, string? missingRoute = null)
    {
        using var response = await ExecuteAsync(method, path, body, missingRoute, cancellationToken).ConfigureAwait(false);
        return await response.Content.ReadFromJsonAsync<T>(Json, cancellationToken).ConfigureAwait(false)
               ?? throw new WebsiteApiException(response.StatusCode, "Réponse vide du site.");
    }

    /// <summary>Appel sans réponse attendue.</summary>
    public async Task SendAsync(HttpMethod method, string path, object? body, CancellationToken cancellationToken, string? missingRoute = null)
    {
        using var response = await ExecuteAsync(method, path, body, missingRoute, cancellationToken).ConfigureAwait(false);
    }

    public async Task<ImageRef> UploadImageAsync(string path, byte[] jpeg, CancellationToken cancellationToken)
    {
        var file = new ByteArrayContent(jpeg);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        var form = new MultipartFormDataContent { { file, "image", "image.jpg" } };
        var dto = await SendAsync<UploadedImageDto>(HttpMethod.Post, path, form, cancellationToken).ConfigureAwait(false);
        return new ImageRef(dto.Ref, Absolute(dto.Url));
    }

    public Task DiscardImageAsync(string path, ImageRef image, CancellationToken cancellationToken) =>
        SendAsync(HttpMethod.Delete, $"{path}?ref={Uri.EscapeDataString(image.Ref)}", null, cancellationToken);

    /// <summary>Échoue si le site n'accepte pas cette clé. La réponse, volumineuse, n'est pas téléchargée.</summary>
    public async Task CheckTokenAsync(string token, CancellationToken cancellationToken)
    {
        using var request = options.CreateApiRequest(HttpMethod.Get, "api/v1/projets", token: token);
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        await EnsureSuccess(response, cancellationToken).ConfigureAwait(false);
    }

    public Task<byte[]> DownloadAsync(string url, CancellationToken cancellationToken) =>
        http.GetByteArrayAsync(new Uri(BaseUrl, url), cancellationToken);

    private async Task<HttpResponseMessage> ExecuteAsync(
        HttpMethod method, string path, object? body, string? missingRoute, CancellationToken cancellationToken)
    {
        var content = body as HttpContent ?? (body is null ? null : JsonContent.Create(body, body.GetType(), options: Json));
        using var request = options.CreateApiRequest(method, path, content);
        var response = await http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        try
        {
            if (response.StatusCode == HttpStatusCode.NotFound && missingRoute is not null)
            {
                throw new WebsiteApiException(response.StatusCode, missingRoute);
            }

            await EnsureSuccess(response, cancellationToken).ConfigureAwait(false);
            return response;
        }
        catch
        {
            response.Dispose();
            throw;
        }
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
            HttpStatusCode.Unauthorized => "Le site refuse la clé API : changez-la dans les Réglages, en bas du menu.",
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
