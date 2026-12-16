using WebsiteContentManager.Desktop.ViewModels;
using WebsiteContentManager.Domain.Affaires;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Desktop.Tests;

/// <summary>Changements du site reportés dans l'application, sans jamais perdre une saisie en cours.</summary>
public sealed class WebsiteSyncTests : MainWindowTests
{
    /// <summary>La base contient des affaires différentes sous le même numéro.</summary>
    private static readonly Affaire Homonym = College with { DatabaseId = 2, Name = "Autre affaire, même numéro" };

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
    public async Task Un_projet_masque_s_ouvre_en_apercu_au_lieu_d_une_page_introuvable()
    {
        const string preview = "https://site/admin/projets/a/apercu";
        Online("v1", Project(1, "a") with { PreviewUrl = preview });
        await Load();
        var editor = Open("a");
        editor.OpenOnWebsiteCommand.Execute(null);
        Assert.Equal("https://site/projet/a/", userInteraction.OpenedUrl);

        // Tant que « Masqué » n'est pas enregistré, la page publique existe toujours.
        editor.Published = false;
        Assert.Equal("Voir sur le site", editor.PageLink?.Label);
        await editor.PublishCommand.ExecuteAsync(null);
        Assert.Equal("Aperçu", editor.PageLink?.Label);
        Assert.Equal("Aperçu", main.Catalog.SelectedRow?.PageLink?.Label);
        main.Catalog.OpenOnWebsiteCommand.Execute(null);
        Assert.Equal(preview, userInteraction.OpenedUrl);
    }

    [Fact]
    public async Task Sans_apercu_sur_le_site_un_projet_masque_n_a_pas_de_lien()
    {
        var project = Project(1, "a");
        Online("v1", project with { Content = project.Content with { Published = false } });
        await Load();

        Assert.Null(Open("a").PageLink);
        Assert.False(main.Catalog.OpenOnWebsiteCommand.CanExecute(null));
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
}
