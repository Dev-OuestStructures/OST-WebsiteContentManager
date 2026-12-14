using WebsiteContentManager.Domain.Affaires;

namespace WebsiteContentManager.Application.Abstractions;

/// <summary>Accès en lecture seule aux affaires de la base de gestion.</summary>
public interface IAffaireReader
{
    /// <summary>Toutes les exécutions et conceptions, avec partenaires et contenu web d'OST-Gestion.</summary>
    Task<IReadOnlyList<Affaire>> ReadAllAsync(CancellationToken cancellationToken);
}
