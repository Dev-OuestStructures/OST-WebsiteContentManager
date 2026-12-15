namespace WebsiteContentManager.Desktop.ViewModels;

/// <summary>Critères de tri de la liste.</summary>
public enum CatalogSort
{
    /// <summary>Ordre de la page Projets (modifiable par glisser-déposer), puis affaires absentes du site.</summary>
    SiteOrder,
    Code,
    Name,
    Year,
    Rating,
}

/// <summary>Choix de tri.</summary>
/// <param name="StartsDescending">Sens appliqué quand on choisit ce tri.</param>
public sealed record SortOption(CatalogSort Sort, string Label, bool StartsDescending)
{
    public static IReadOnlyList<SortOption> CreateAll() =>
    [
        new(CatalogSort.SiteOrder, "Ordre du site", false),
        new(CatalogSort.Code, "Numéro d'affaire", true),
        new(CatalogSort.Name, "Nom", false),
        new(CatalogSort.Year, "Année", true),
        new(CatalogSort.Rating, "Présentation", false),
    ];

    public IReadOnlyList<CatalogRowViewModel> Apply(IEnumerable<CatalogRowViewModel> rows, bool descending)
    {
        var sorted = Sort switch
        {
            CatalogSort.SiteOrder => rows.OrderBy(row => row.Position ?? int.MaxValue),
            CatalogSort.Code => Then(rows.OrderBy(row => row.IsWithoutAffaire), row => row.Code, StringComparer.Ordinal, descending),
            CatalogSort.Name => Then(rows.OrderBy(_ => 0), row => row.Title, StringComparer.CurrentCultureIgnoreCase, descending),
            CatalogSort.Year => Then(rows.OrderBy(_ => 0), row => row.Year, null, descending),
            // Les projets du site d'abord : ce sont eux que les visiteurs voient.
            _ => Then(rows.OrderBy(row => !row.IsOnWebsite), row => row.Rating, null, descending),
        };
        return sorted
            .ThenByDescending(row => row.Year)
            .ThenByDescending(row => row.Code, StringComparer.Ordinal)
            .ToList();
    }

    private static IOrderedEnumerable<CatalogRowViewModel> Then<TKey>(
        IOrderedEnumerable<CatalogRowViewModel> rows,
        Func<CatalogRowViewModel, TKey> key,
        IComparer<TKey>? comparer,
        bool descending) =>
        descending ? rows.ThenByDescending(key, comparer) : rows.ThenBy(key, comparer);
}
