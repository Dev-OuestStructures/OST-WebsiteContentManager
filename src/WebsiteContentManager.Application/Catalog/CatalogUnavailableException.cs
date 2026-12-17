namespace WebsiteContentManager.Application.Catalog;

/// <summary>Ni la base ni le site ne répondent.</summary>
public sealed class CatalogUnavailableException(IReadOnlyList<string> reasons)
    : Exception(string.Join(Environment.NewLine, reasons))
{
}
