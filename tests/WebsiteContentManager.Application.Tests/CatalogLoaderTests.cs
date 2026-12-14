using WebsiteContentManager.Application.Catalog;
using WebsiteContentManager.Domain.Affaires;

namespace WebsiteContentManager.Application.Tests;

public sealed class CatalogLoaderTests
{
    [Fact]
    public void Une_ligne_par_affaire_et_une_par_projet_sans_affaire_connue()
    {
        var affaire = TestData.Affaire();
        var linked = TestData.Project(affaire.Code) with { Slug = "lie" };
        var unlinked = TestData.Project() with { Slug = "libre" };
        var orphan = TestData.Project(AffaireCode.Parse("99-999")) with { Slug = "orphelin" };

        var entries = CatalogLoader.Combine([affaire], [linked, unlinked, orphan]);

        Assert.Equal(3, entries.Count);
        Assert.Same(linked, entries.Single(e => e.Affaire is not null).Project);
        Assert.Equal(new[] { "libre", "orphelin" }, entries.Where(e => e.Affaire is null).Select(e => e.Project!.Slug));
    }
}
