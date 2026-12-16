using System.Net.Http.Headers;

namespace WebsiteContentManager.Infrastructure.Website;

/// <summary>Section « Website » de la configuration.</summary>
public sealed class WebsiteOptions
{
    public const string SectionName = "Website";

    /// <summary>Adresse du site géré (provisoire : https://poc.ouest-structures.com/).</summary>
    public Uri BaseUrl { get; set; } = new("https://poc.ouest-structures.com/");

    /// <summary>
    /// Clé de l'API de contenu (CONTENT_API_TOKEN du site ; secret : appsettings.Local.json).
    /// Remplacée par celle saisie dans l'application, s'il y en a une (<see cref="ApiKeyStore"/>).
    /// </summary>
    public string ApiToken { get; set; } = string.Empty;

    /// <summary>Requête à l'API de contenu, avec sa clé.</summary>
    /// <param name="token">Clé à essayer ; par défaut, celle de l'application.</param>
    internal HttpRequestMessage CreateApiRequest(HttpMethod method, string path, HttpContent? content = null, string? token = null)
    {
        token ??= ApiToken;
        if (string.IsNullOrWhiteSpace(token))
        {
            throw new InvalidOperationException("Clé API du site absente : ajoutez-la dans les Réglages, en bas du menu.");
        }

        var request = new HttpRequestMessage(method, new Uri(BaseUrl, path)) { Content = content };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return request;
    }
}
