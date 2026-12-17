using WebsiteContentManager.Desktop.Services;
using WebsiteContentManager.Desktop.ViewModels;
using WebsiteContentManager.Domain.Affaires;
using WebsiteContentManager.Domain.Catalog;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Desktop.Tests;

/// <summary>Ordre du site depuis la liste : glisser-déposer, clavier, enregistrement, rechargement.</summary>
public sealed class CatalogOrderTests : IDisposable
{
    private readonly FakeWebsite website = new();
    private readonly FakeUserInteraction userInteraction = new();
    private readonly CatalogViewModel catalog;

    public CatalogOrderTests()
    {
        var images = new NoImages();
        catalog = new CatalogViewModel(new SiteOrderViewModel(website), new ImagePreviewLoader(images, images), userInteraction);
        // Années volontairement mélangées : l'ordre affiché est celui du site.
        Load(Project("a", 0, 2020), Project("b", 1, 2024, isPublished: false), Project("c", 2, 2022), Project("d", 3, 2021));
    }

    public void Dispose() => catalog.Dispose();

    [Fact]
    public void Affiche_l_ordre_du_site_puis_les_affaires_absentes()
    {
        Assert.Equal("a,b,c,d,21-407", Shown());
        Assert.Equal(["1", "2", "3", "4", ""], catalog.VisibleRows.Select(row => row.RankLabel));
    }

    [Fact]
    public async Task Deposer_puis_enregistrer_envoie_l_ordre_complet_et_l_ordre_de_depart()
    {
        Drop("a", "c", after: true);

        Assert.Equal("b,c,a,d,21-407", Shown());
        Assert.Null(website.SavedOrder);

        await catalog.Order.SaveCommand.ExecuteAsync(null);

        Assert.Equal(["b", "c", "a", "d"], website.SavedOrder);
        Assert.Equal(["a", "b", "c", "d"], website.PreviousOrder);
        Assert.False(catalog.Order.IsModified);
    }

    [Fact]
    public async Task Un_refus_du_site_conserve_les_deplacements()
    {
        website.Failure = "Ordre modifié entre-temps.";
        Drop("d", "a", after: false);

        await catalog.Order.SaveCommand.ExecuteAsync(null);

        Assert.Equal("Ordre modifié entre-temps.", catalog.Order.Error);
        Assert.True(catalog.Order.IsModified);
        Assert.Equal("d,a,b,c,21-407", Shown());
    }

    [Fact]
    public void Dans_une_liste_filtree_le_projet_se_place_a_cote_de_la_ligne_visee()
    {
        catalog.SelectedFilter = catalog.Filters.Single(filter => filter.Filter == CatalogFilter.Online);
        Assert.Equal("a,c,d", Shown());

        Drop("d", "c", after: false);

        Assert.Equal("a,d,c", Shown());
        // « b », masqué et donc hors du filtre, n'a pas bougé.
        Assert.Equal(1, Row("b").Position);
    }

    [Fact]
    public async Task Commandes_de_deplacement_de_la_ligne_choisie()
    {
        catalog.SelectedRow = Row("c");

        catalog.MoveUpCommand.Execute(null);
        Assert.Equal("a,c,b,d,21-407", Shown());
        catalog.MoveLastCommand.Execute(null);
        Assert.Equal("a,b,d,c,21-407", Shown());
        userInteraction.Number = 2;
        await catalog.MoveToPositionCommand.ExecuteAsync(null);
        Assert.Equal("a,c,b,d,21-407", Shown());
        catalog.Order.ResetCommand.Execute(null);
        Assert.Equal("a,b,c,d,21-407", Shown());
        Assert.Equal("c", catalog.SelectedRow?.Slug);
    }

    [Fact]
    public void Seuls_les_projets_du_site_se_deplacent_et_seulement_dans_l_ordre_du_site()
    {
        IReorderHost host = catalog;
        Assert.True(host.CanDrag(Row("a")));
        Assert.False(host.CanDrag(catalog.VisibleRows[^1]));
        Assert.False(host.CanDrop(Row("a"), catalog.VisibleRows[^1]));

        catalog.SelectedSort = catalog.SortOptions.Single(option => option.Sort == CatalogSort.Year);

        Assert.True(catalog.IsDescending);
        Assert.Equal("b", catalog.VisibleRows[0].Slug);
        Assert.False(host.CanDrag(Row("a")));
    }

    [Fact]
    public void Recharger_garde_les_deplacements_meme_si_l_ordre_du_site_a_change()
    {
        Drop("a", "b", after: true);

        Load(Project("a", 0), Project("b", 1), Project("c", 2), Project("d", 3));
        Assert.Equal("b,a,c,d,21-407", Shown());
        Assert.True(catalog.Order.IsModified);

        Load(Project("d", 0), Project("a", 1), Project("b", 2), Project("c", 3));
        Assert.Equal("d,b,a,c,21-407", Shown());
        Assert.True(catalog.Order.IsModified);
        Assert.True(catalog.Order.HasNotice);
        Assert.False(catalog.Order.HasError);
    }

    [Fact]
    public void Recharger_garde_les_lignes_et_la_liste_affichee()
    {
        var list = catalog.VisibleRows;
        var row = Row("b");
        catalog.SelectedRow = row;

        Load(Project("nouveau", 0), Project("a", 1), Project("b", 2), Project("d", 3));

        Assert.Equal("nouveau,a,b,d,21-407", Shown());
        // Mêmes objets : la liste à l'écran garde son défilement et sa sélection.
        Assert.Same(list, catalog.VisibleRows);
        Assert.Same(row, Row("b"));
        Assert.Same(row, catalog.SelectedRow);
    }

    private void Load(params WebProject[] projects) => catalog.Load(
        [
            new CatalogEntry(
                new Affaire
                {
                    Code = AffaireCode.Parse("21-407"),
                    Kind = AffaireKind.Execution,
                    DatabaseId = 1,
                    Name = "Collège Public",
                    City = "MELESSE",
                    Year = 2010,
                },
                null),
            .. projects.Select(project => new CatalogEntry(null, project)),
        ],
        isWebsiteAvailable: true);

    private void Drop(string slug, string target, bool after) => ((IReorderHost)catalog).Reorder(Row(slug), Row(target), after);

    private CatalogRowViewModel Row(string slug) => catalog.AllRows.Single(row => row.Slug == slug);

    private string Shown() => string.Join(',', catalog.VisibleRows.Select(row => row.Slug ?? row.Code));

    private static WebProject Project(string slug, int position, int year = 2020, bool isPublished = true) => new(
        slug, position, null, $"https://site/projet/{slug}/",
        new ProjectContent
        {
            Title = slug,
            Year = year,
            Published = isPublished,
            Thumbnail = new ImageRef($"/uploads/projects/{slug}.jpg", $"https://site/{slug}.jpg"),
        });
}
