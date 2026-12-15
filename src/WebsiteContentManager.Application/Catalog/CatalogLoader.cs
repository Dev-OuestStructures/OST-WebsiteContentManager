using System.Diagnostics;
using WebsiteContentManager.Application.Abstractions;
using WebsiteContentManager.Domain.Affaires;
using WebsiteContentManager.Domain.Catalog;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Application.Catalog;

/// <summary>
/// Charge en parallèle les affaires (base, lecture seule) et les projets du
/// site, puis les réunit : une ligne par affaire, plus une ligne par projet
/// du site qui n'est relié à aucune affaire.
/// </summary>
public sealed class CatalogLoader(IAffaireReader affaireReader, IWebsiteGateway website)
{
    public async Task<CatalogSnapshot> LoadAsync(CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        var affairesTask = affaireReader.ReadAllAsync(cancellationToken);
        var websiteTask = website.GetCatalogAsync(cancellationToken);

        var warnings = new List<string>();
        var affaires = await TryGet(affairesTask, "Base de gestion indisponible", warnings);
        var catalog = await TryGet(websiteTask, "Site indisponible", warnings);
        if (warnings.Count == 2)
        {
            throw new CatalogUnavailableException(warnings);
        }

        var projects = catalog?.Projects ?? [];
        return new CatalogSnapshot(
            Combine(affaires ?? [], projects),
            catalog?.Types ?? [],
            catalog?.Materials ?? [],
            warnings,
            stopwatch.Elapsed)
        {
            IsWebsiteAvailable = catalog is not null,
            IsDatabaseAvailable = affaires is not null,
        };
    }

    internal static IReadOnlyList<CatalogEntry> Combine(IReadOnlyList<Affaire> affaires, IReadOnlyList<WebProject> projects)
    {
        var projectByCode = projects
            .Where(project => project.AffaireCode is not null)
            .ToDictionary(project => project.AffaireCode!);
        var knownCodes = affaires.Select(affaire => affaire.Code).ToHashSet();

        var entries = new List<CatalogEntry>(affaires.Count + projects.Count);
        entries.AddRange(affaires.Select(affaire => new CatalogEntry(affaire, projectByCode.GetValueOrDefault(affaire.Code))));
        // Projets sans affaire, ou reliés à une affaire absente de la base (supprimée ?).
        entries.AddRange(projects
            .Where(project => project.AffaireCode is null || !knownCodes.Contains(project.AffaireCode))
            .Select(project => new CatalogEntry(null, project)));
        return entries;
    }

    private static async Task<T?> TryGet<T>(Task<T> task, string label, List<string> warnings)
        where T : class
    {
        try
        {
            return await task.ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            warnings.Add($"{label} : {exception.Message}");
            return null;
        }
    }
}

/// <summary>Ni la base ni le site ne répondent.</summary>
public sealed class CatalogUnavailableException(IReadOnlyList<string> reasons)
    : Exception(string.Join(Environment.NewLine, reasons))
{
}
