using WebsiteContentManager.Application.Catalog;
using WebsiteContentManager.Application.Editing;
using WebsiteContentManager.Application.Matching;
using WebsiteContentManager.Desktop.Services;
using WebsiteContentManager.Desktop.ViewModels;
using WebsiteContentManager.Domain.Affaires;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Desktop.Tests;

/// <summary>Changements du site reportés dans l'application, sans jamais perdre une saisie en cours.</summary>
public sealed class WebsiteSyncTests
{
    private static readonly Affaire College = new()
    {
        Code = AffaireCode.Parse("21-407"),
        Kind = AffaireKind.Execution,
        DatabaseId = 1,
        Name = "Collège Public",
        City = "MELESSE",
        Year = 2010,
    };

    /// <summary>La base contient des affaires différentes sous le même numéro.</summary>
    private static readonly Affaire Homonym = College with { DatabaseId = 2, Name = "Autre affaire, même numéro" };

    private readonly FakeAffaires affaires = new() { Affaires = [College] };
    private readonly FakeWebsite website = new();
    private readonly FakeWebsiteEvents events = new();
    private readonly MainWindowViewModel main;

    public WebsiteSyncTests()
    {
        var images = new NoImages();
        var previews = new ImagePreviewLoader(images, images);
        var userInteraction = new FakeUserInteraction();
        main = new MainWindowViewModel(
            new CatalogLoader(affaires, website),
            new WebsiteWatcher(events),
            new EditorFactory(new ProjectPublisher(website, images, images), new FakePhotos(), previews, userInteraction),
            new CatalogViewModel(new SiteOrderViewModel(website), previews, userInteraction),
            new MatchingViewModel(new MatchingService(website)),
            new Appearance(Path.Combine(Path.GetTempPath(), "ost-affichage-absent.json")),
            userInteraction);
        Online("v1", Project(1, "a"), Project(2, "b"));
    }

    [Fact]
    public async Task Une_saisie_ramenee_au_contenu_du_site_n_est_plus_une_modification()
    {
        await Load();
        var editor = Open("a");
        var modified = main.Catalog.Filters.Single(filter => filter.Filter == CatalogFilter.Modified);
        var mission = editor.Mission;

        editor.Mission = "EXE modifiée";
        Assert.Equal(["Mission"], editor.Changes);
        Assert.Equal(1, modified.Count);
        Assert.True(main.HasPendingChanges);

        editor.Mission = mission;
        Assert.False(editor.IsDirty);
        Assert.Equal(0, modified.Count);
        Assert.False(main.HasPendingChanges);
    }

    [Fact]
    public async Task Un_filtre_du_menu_reste_visible_au_dessus_de_la_liste_tant_qu_il_est_actif()
    {
        await Load();
        var hidden = main.Catalog.Filters.Single(filter => filter.Filter == CatalogFilter.Hidden);
        Assert.False(hidden.IsShown);

        main.Catalog.SelectedFilter = hidden;
        Assert.True(hidden.IsShown);
        Assert.True(main.Catalog.HasCriteria);

        main.Catalog.ShowAllCommand.Execute(null);
        Assert.False(hidden.IsShown);
        Assert.False(main.Catalog.HasCriteria);
    }

    [Fact]
    public async Task Une_annonce_du_site_met_a_jour_la_liste_et_la_fiche_ouverte()
    {
        using var closing = new CancellationTokenSource();
        await Load();
        var editor = Open("a");
        var following = main.FollowWebsiteAsync(closing.Token);

        events.Announce("v1");
        await Until(() => main.IsLive);
        Assert.Equal(1, website.CatalogReads);

        Online("v2", Project(2, "b"), Project(1, "a", "Titre du collègue"));
        events.Announce("v2");
        await Until(() => editor.Title == "Titre du collègue");

        Assert.Same(editor, main.Editor);
        Assert.False(editor.IsDirty);
        Assert.Equal(["b", "a"], main.Catalog.VisibleRows.Where(row => row.IsOnWebsite).Select(row => row.Slug));
        await closing.CancelAsync();
        await following;
    }

    [Fact]
    public async Task Une_fiche_en_cours_demande_quelle_version_garder()
    {
        await Load();
        var editor = Open("a");
        editor.Description = "Ma saisie";

        Online("v2", Project(1, "a", "Titre du collègue"), Project(2, "b"));
        await Load();

        Assert.Equal(WebsiteConflict.Modified, editor.Conflict);
        Assert.Equal("Ma saisie", editor.Description);
        Assert.False(editor.PublishCommand.CanExecute(null));

        editor.ResetCommand.Execute(null);

        Assert.Equal("Titre du collègue", editor.Title);
        Assert.False(editor.HasConflict);
        Assert.False(main.HasPendingChanges);
    }

    [Fact]
    public async Task Garder_sa_version_permet_de_l_enregistrer_sans_les_photos_retirees_du_site()
    {
        Online("v1", Project(1, "a", gallery: ["1", "2"]));
        await Load();
        var editor = Open("a");
        editor.Description = "Ma saisie";
        Online("v2", Project(1, "a", gallery: ["2"]));
        await Load();

        editor.KeepMineCommand.Execute(null);
        await editor.PublishCommand.ExecuteAsync(null);

        Assert.Empty(editor.Errors);
        Assert.Equal("Ma saisie", website.LastContent?.Description);
        Assert.Equal(["2"], website.LastContent?.Gallery.Select(image => image.Ref));
    }

    [Fact]
    public async Task Un_changement_ailleurs_ne_derange_pas_la_fiche_en_cours()
    {
        await Load();
        var editor = Open("a");
        editor.Description = "Ma saisie";

        Online("v2", Project(2, "b", "Autre titre"), Project(1, "a"));
        await Load();

        Assert.False(editor.HasConflict);
        Assert.True(editor.PublishCommand.CanExecute(null));
        Assert.True(Row("a").IsModified);
    }

    [Fact]
    public async Task Un_projet_renomme_puis_relie_a_une_affaire_garde_sa_fiche_en_cours()
    {
        await Load();
        var editor = Open("a");
        editor.Description = "Ma saisie";

        Online("v2", Project(1, "nouvelle-adresse") with { AffaireCode = College.Code }, Project(2, "b"));
        await Load();

        var row = Row("nouvelle-adresse");
        Assert.Equal(College, row.Entry.Affaire);
        Assert.Same(row, main.Catalog.SelectedRow);
        Assert.Same(editor, main.Editor);
        Assert.True(row.IsModified);
        Assert.Equal("Ma saisie", editor.Description);
    }

    [Fact]
    public async Task Un_projet_supprime_ferme_sa_fiche_sauf_si_elle_est_en_cours()
    {
        await Load();
        Open("a");
        Online("v2", Project(2, "b"));
        await Load();
        Assert.Null(main.Editor);

        var editor = Open("b");
        editor.Description = "Ma saisie";
        Online("v3");
        await Load();

        Assert.Same(editor, main.Editor);
        Assert.True(editor.IsGone);
        Assert.False(editor.KeepMineCommand.CanExecute(null));
        Assert.True(main.HasPendingChanges);

        editor.ResetCommand.Execute(null);
        Assert.Null(main.Editor);
        Assert.False(main.HasPendingChanges);
    }

    [Fact]
    public async Task Deux_affaires_de_meme_numero_gardent_chacune_leur_ligne()
    {
        affaires.Affaires = [College, Homonym];
        await Load();
        var second = main.Catalog.AllRows.Single(row => row.Entry.Affaire == Homonym);
        main.Catalog.SelectedRow = second;
        var editor = main.Editor!;
        Assert.Equal(Homonym, editor.Entry.Affaire);

        // Relié par son numéro, le projet apparaît sur les deux lignes mais une seule fois dans l'ordre.
        Online("v2", Project(1, "a") with { AffaireCode = College.Code }, Project(2, "b"));
        await Load();
        await Load();

        Assert.Empty(main.Warnings);
        Assert.Equal(2, main.Catalog.AllRows.Count(row => row.Slug == "a"));
        Assert.Equal(2, main.Catalog.Order.Count);
        Assert.Same(second, main.Catalog.SelectedRow);
        Assert.Same(editor, main.Editor);
    }

    [Fact]
    public async Task Les_rapprochements_coches_restent_coches()
    {
        await Load();
        var row = main.Matching.Rows.Single(r => r.Project.Slug == "a");
        row.Affaire = College;
        row.IsChecked = true;

        Online("v2", Project(2, "b", "Autre titre"), Project(1, "a"));
        await Load();

        Assert.Contains(row, main.Matching.Rows);
        Assert.True(row.IsChecked);
    }

    private Task Load() => main.LoadCommand.ExecuteAsync(null);

    private void Online(string version, params WebProject[] projects) => website.Catalog =
        new WebsiteCatalog([], [], projects.Select((project, index) => project with { Position = index }).ToList()) { Version = version };

    private CatalogRowViewModel Row(string slug) => main.Catalog.AllRows.Single(row => row.Slug == slug);

    private ProjectEditorViewModel Open(string slug)
    {
        main.Catalog.SelectedRow = Row(slug);
        return main.Editor!;
    }

    private static async Task Until(Func<bool> condition)
    {
        var limit = DateTime.UtcNow.AddSeconds(5);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < limit, "Délai dépassé.");
            await Task.Delay(10);
        }
    }

    private static WebProject Project(int id, string slug, string? title = null, string[]? gallery = null) => new(
        slug, 0, null, $"https://site/projet/{slug}/",
        new ProjectContent
        {
            Title = title ?? $"Projet {id}",
            Year = 2020,
            Published = true,
            Thumbnail = new ImageRef("t", "https://site/t.jpg"),
            Gallery = (gallery ?? []).Select(name => new ImageRef(name, $"https://site/{name}.jpg")).ToList(),
        })
    {
        Id = id,
    };
}
