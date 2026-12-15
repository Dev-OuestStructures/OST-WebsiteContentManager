namespace WebsiteContentManager.Application.Abstractions;

/// <summary>Annonces du site : son catalogue a changé.</summary>
public interface IWebsiteEvents
{
    /// <summary>
    /// Ouvre une connexion et renvoie la version du catalogue, d'abord celle du
    /// moment, puis une par changement. Se termine, ou échoue, avec la connexion.
    /// </summary>
    IAsyncEnumerable<string> ListenAsync(CancellationToken cancellationToken);
}
