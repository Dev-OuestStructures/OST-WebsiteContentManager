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

        var (affaires, databaseWarning) = await TryGet(affairesTask, "Base de gestion indisponible");
        var (catalog, websiteWarning) = await TryGet(websiteTask, "Site indisponible");
        if (databaseWarning is not null && websiteWarning is not null)
        {
            throw new CatalogUnavailableException([databaseWarning, websiteWarning]);
        }

        return Snapshot(affaires ?? [], catalog ?? new WebsiteCatalog([], [], []), stopwatch) with
        {
            DatabaseWarning = databaseWarning,
            WebsiteWarning = websiteWarning,
        };
    }

    /// <summary>Relit seulement le site : les affaires de <paramref name="current"/> sont gardées.</summary>
    public async Task<CatalogSnapshot> RefreshWebsiteAsync(CatalogSnapshot current, CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        var catalog = await website.GetCatalogAsync(cancellationToken);
        var affaires = current.Entries.Select(entry => entry.Affaire).OfType<Affaire>().ToList();
        return Snapshot(affaires, catalog, stopwatch) with { DatabaseWarning = current.DatabaseWarning };
    }

    private static CatalogSnapshot Snapshot(IReadOnlyList<Affaire> affaires, WebsiteCatalog catalog, Stopwatch stopwatch) =>
        new(Combine(affaires, catalog.Projects), catalog.Types, catalog.Materials, stopwatch.Elapsed)
        {
            WebsiteVersion = catalog.Version,
        };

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

    private static async Task<(T? Result, string? Warning)> TryGet<T>(Task<T> task, string label)
        where T : class
    {
        try
        {
            return (await task.ConfigureAwait(false), null);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return (null, $"{label} : {exception.Message}");
        }
    }
}

/// <summary>Ni la base ni le site ne répondent.</summary>
public sealed class CatalogUnavailableException(IReadOnlyList<string> reasons)
    : Exception(string.Join(Environment.NewLine, reasons))
{
}
