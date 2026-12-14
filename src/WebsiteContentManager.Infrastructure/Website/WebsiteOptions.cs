namespace WebsiteContentManager.Infrastructure.Website;

/// <summary>Section « Website » de la configuration.</summary>
public sealed class WebsiteOptions
{
    public const string SectionName = "Website";

    /// <summary>Adresse du site géré (provisoire : https://poc.ouest-structures.com/).</summary>
    public Uri BaseUrl { get; set; } = new("https://poc.ouest-structures.com/");

    /// <summary>Jeton de l'API de contenu (CONTENT_API_TOKEN du site ; secret : appsettings.Local.json).</summary>
    public string ApiToken { get; set; } = string.Empty;
}
