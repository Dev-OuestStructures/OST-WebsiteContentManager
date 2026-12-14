using WebsiteContentManager.Application.Abstractions;
using WebsiteContentManager.Application.Catalog;
using WebsiteContentManager.Domain.Affaires;
using WebsiteContentManager.Domain.Matching;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Application.Matching;

/// <summary>Rapprochement des projets du site avec les affaires : propositions, puis validation.</summary>
public sealed class MatchingService(IWebsiteGateway website)
{
    private readonly ProjectMatcher matcher = new();

    /// <summary>Propositions pour les projets du site sans affaire, parmi les affaires sans projet.</summary>
    public IReadOnlyList<MatchProposal> Propose(CatalogSnapshot snapshot)
    {
        var unlinked = snapshot.Entries.Where(e => e.Affaire is null).Select(e => e.Project!);
        var free = snapshot.Entries.Where(e => e.Affaire is not null && e.Project is null).Select(e => e.Affaire!);
        return matcher.Propose(unlinked, free);
    }

    public Task<WebProject> LinkAsync(WebProject project, AffaireCode? affaireCode, CancellationToken cancellationToken) =>
        website.LinkAffaireAsync(project.Slug, affaireCode, cancellationToken);
}
