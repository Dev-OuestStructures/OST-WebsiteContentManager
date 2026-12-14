using WebsiteContentManager.Domain.Affaires;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Domain.Matching;

/// <summary>
/// Propose, pour chaque projet du site sans affaire, l'affaire la plus
/// probable. Indices, du plus fort au plus faible :
/// <list type="number">
/// <item>titre identique au titre web saisi dans OST-Gestion (les projets
/// du site historique ont été générés à partir de ce titre) ;</item>
/// <item>mots communs entre le titre et « nom + ville » de l'affaire ;</item>
/// <item>année proche.</item>
/// </list>
/// Chaque affaire n'est proposée qu'une fois (au projet le plus ressemblant).
/// </summary>
public sealed class ProjectMatcher
{
    /// <summary>En dessous, aucune proposition : l'utilisateur choisira lui-même.</summary>
    public const double MinimumScore = 0.55;

    private const double YearBonus = 0.1;
    private const double YearPenalty = 0.15;

    public IReadOnlyList<MatchProposal> Propose(IEnumerable<WebProject> unlinkedProjects, IEnumerable<Affaire> freeAffaires)
    {
        var candidates = freeAffaires.Select(AffaireIndex.Of).ToList();
        var byLegacyTitle = candidates
            .Where(index => index.LegacyTitle.Length > 0)
            .GroupBy(index => index.LegacyTitle)
            .ToDictionary(group => group.Key, group => group.ToList());

        var scored = new List<MatchProposal>();
        foreach (var project in unlinkedProjects)
        {
            var best = BestMatch(project, candidates, byLegacyTitle);
            if (best is not null)
            {
                scored.Add(best);
            }
        }

        return AssignEachAffaireOnce(scored);
    }

    private static MatchProposal? BestMatch(
        WebProject project,
        List<AffaireIndex> candidates,
        Dictionary<string, List<AffaireIndex>> byLegacyTitle)
    {
        var title = TextNormalizer.Normalize(project.Content.Title);
        if (byLegacyTitle.TryGetValue(title, out var sameTitle))
        {
            var exact = sameTitle.MinBy(index => Math.Abs(index.Affaire.Year - project.Content.Year))!;
            return new MatchProposal(project, exact.Affaire, 1.0, "Titre identique au titre web d'OST-Gestion");
        }

        var titleTokens = TextNormalizer.Tokens(project.Content.Title);
        MatchProposal? best = null;
        foreach (var index in candidates)
        {
            var similarity = TextNormalizer.Similarity(titleTokens, index.Tokens);
            if (similarity == 0)
            {
                continue;
            }

            var gap = Math.Abs(index.Affaire.Year - project.Content.Year);
            var score = Math.Clamp(similarity + (gap <= 1 ? YearBonus : -YearPenalty), 0, 0.99);
            if (score >= MinimumScore && score > (best?.Score ?? 0))
            {
                best = new MatchProposal(project, index.Affaire, score, Reason(similarity, gap));
            }
        }

        return best;
    }

    private static string Reason(double similarity, int yearGap) =>
        $"{similarity:P0} de mots en commun avec le nom et la ville"
        + (yearGap <= 1 ? ", même année" : $", {yearGap} ans d'écart");

    private static IReadOnlyList<MatchProposal> AssignEachAffaireOnce(IEnumerable<MatchProposal> proposals)
    {
        var taken = new HashSet<AffaireCode>();
        var result = new List<MatchProposal>();
        foreach (var proposal in proposals.OrderByDescending(p => p.Score))
        {
            if (taken.Add(proposal.Affaire.Code))
            {
                result.Add(proposal);
            }
        }

        return result.OrderBy(p => p.Project.Position).ToList();
    }

    /// <summary>Données de comparaison calculées une seule fois par affaire.</summary>
    private sealed record AffaireIndex(Affaire Affaire, IReadOnlySet<string> Tokens, string LegacyTitle)
    {
        public static AffaireIndex Of(Affaire affaire) => new(
            affaire,
            TextNormalizer.Tokens($"{affaire.Name} {affaire.City} {affaire.LegacyContent?.Title}"),
            affaire.LegacyContent?.HasTitle == true ? TextNormalizer.Normalize(affaire.LegacyContent.Title) : string.Empty);
    }
}
