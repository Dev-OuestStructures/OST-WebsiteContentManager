namespace WebsiteContentManager.Application.Abstractions;

/// <summary>Contenus du site suivis en direct.</summary>
public enum WebsiteContent
{
    /// <summary>Projets, leur ordre et les catégories.</summary>
    Projects,
    /// <summary>Diaporama de la page d'accueil.</summary>
    HomeCarousel,
}

/// <summary>Un contenu du site est maintenant à cette version.</summary>
public sealed record WebsiteChange(WebsiteContent Content, string Version);

/// <summary>Annonces du site : un de ses contenus a changé.</summary>
public interface IWebsiteEvents
{
    /// <summary>
    /// Ouvre une connexion et renvoie la version de chaque contenu, d'abord
    /// celle du moment, puis une par changement. Se termine, ou échoue, avec
    /// la connexion.
    /// </summary>
    IAsyncEnumerable<WebsiteChange> ListenAsync(CancellationToken cancellationToken);
}
