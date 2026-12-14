using WebsiteContentManager.Domain.Affaires;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Domain.Matching;

/// <summary>Niveau de confiance d'un rapprochement proposé.</summary>
public enum MatchConfidence
{
    /// <summary>À vérifier par l'utilisateur.</summary>
    Uncertain,
    /// <summary>Quasi certain : peut être validé en lot.</summary>
    Certain,
}

/// <summary>Rapprochement proposé entre un projet du site et une affaire.</summary>
/// <param name="Score">De 0 à 1.</param>
/// <param name="Reason">Explication affichée à l'utilisateur.</param>
public sealed record MatchProposal(WebProject Project, Affaire Affaire, double Score, string Reason)
{
    public const double CertainThreshold = 0.9;

    public MatchConfidence Confidence => Score >= CertainThreshold ? MatchConfidence.Certain : MatchConfidence.Uncertain;
}
