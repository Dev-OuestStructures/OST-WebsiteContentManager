using System.Net;

namespace WebsiteContentManager.Infrastructure.Website;

/// <summary>Refus ou panne de l'API du site, avec le message renvoyé par le site.</summary>
public sealed class WebsiteApiException(HttpStatusCode status, string message) : Exception(message)
{
    public HttpStatusCode Status { get; } = status;
}
