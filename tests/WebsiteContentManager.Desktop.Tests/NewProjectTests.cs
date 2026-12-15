using WebsiteContentManager.Desktop.ViewModels;
using WebsiteContentManager.Domain.Affaires;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Desktop.Tests;

/// <summary>« Nouveau projet » : à partir d'une affaire, ou sans affaire.</summary>
public sealed class NewProjectTests : MainWindowTests
{
    [Fact]
    public async Task Seules_les_affaires_absentes_du_site_sont_proposees()
    {
        var published = College with { DatabaseId = 3, Code = AffaireCode.Parse("22-100"), Name = "Déjà en ligne" };
        affaires.Affaires = [College, published];
        Online("v1", Project(1, "a") with { AffaireCode = published.Code });
        await Load();

        main.NewProjectPicker.Open();
        Assert.Equal(College, Assert.Single(main.NewProjectPicker.Rows).Entry.Affaire);

        main.NewProjectPicker.SearchText = "melesse college";
        Assert.Single(main.NewProjectPicker.Rows);
        main.NewProjectPicker.SearchText = "introuvable";
        Assert.True(main.NewProjectPicker.IsEmpty);
    }

    [Fact]
    public async Task Choisir_une_affaire_ouvre_sa_fiche_meme_cachee_par_un_filtre()
    {
        await Load();
        main.Catalog.SelectedFilter = main.Catalog.Filters.Single(filter => filter.Filter == CatalogFilter.Hidden);
        main.NewProjectPicker.Open();

        main.NewProjectPicker.Pick(main.NewProjectPicker.Rows[0]);

        Assert.Equal(College, main.Editor?.Entry.Affaire);
        Assert.Contains(main.Catalog.SelectedRow, main.Catalog.VisibleRows);
    }

    [Fact]
    public async Task Un_projet_sans_affaire_reste_en_tete_de_liste_et_survit_a_un_changement_du_site()
    {
        await Load();
        var editor = Create();
        Assert.True(editor.IsNewProject);
        editor.Title = "Halle couverte";

        main.Catalog.SelectedFilter = main.Catalog.Filters.Single(filter => filter.Filter == CatalogFilter.Hidden);
        Online("v2", Project(2, "b"));
        await Load();

        var row = main.Catalog.VisibleRows[0];
        Assert.True(row.IsNewProject);
        Assert.Equal("Halle couverte", row.Title);
        Assert.Same(editor, main.Editor);
        Assert.False(editor.HasConflict);
        Assert.Equal("Halle couverte", editor.Title);
        Assert.True(main.HasPendingChanges);
    }

    [Fact]
    public async Task Un_projet_vierge_n_est_pas_cree_deux_fois()
    {
        await Load();
        var first = Create();
        Assert.Same(first.Entry, Create().Entry);

        main.Editor!.Title = "Halle couverte";
        Assert.NotSame(first.Entry, Create().Entry);
        Assert.Equal(2, main.Catalog.AllRows.Count(row => row.IsNewProject));
    }

    [Fact]
    public async Task Abandonner_retire_le_projet_de_la_liste()
    {
        await Load();
        var editor = Create();
        Assert.True(editor.ResetCommand.CanExecute(null));
        editor.Title = "Halle couverte";

        editor.ResetCommand.Execute(null);

        Assert.Null(main.Editor);
        Assert.DoesNotContain(main.Catalog.AllRows, row => row.IsNewProject);
        Assert.False(main.HasPendingChanges);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Une_fois_enregistre_le_projet_n_a_qu_une_ligne(bool isAnnouncedFirst)
    {
        await Load();
        var editor = Create();
        editor.Title = "Halle couverte";
        editor.Coordinates = "48.1173, -1.6778";
        editor.UseCoordinatesCommand.Execute(null);
        var architects = editor.PartnerGroups.Single(group => group.Role == PartnerRole.Architect);
        architects.NewName = " Atelier Dupont ";
        architects.AddNameCommand.Execute(null);
        editor.AddLocalImages([@"X:\photo.jpg"]);
        if (isAnnouncedFirst)
        {
            website.OnCreated = _ => Load();
        }

        await editor.PublishCommand.ExecuteAsync(null);

        Assert.Empty(editor.Errors);
        Assert.Equal(["Atelier Dupont"], website.LastContent?.Architects);
        Assert.Equal(new GeoPoint(48.1173, -1.6778), website.LastContent?.Location);
        var row = Assert.Single(main.Catalog.AllRows, candidate => candidate.Title == "Halle couverte");
        Assert.False(row.IsNewProject);
        Assert.Same(row, main.Catalog.SelectedRow);
        Assert.Same(editor, main.Editor);
        Assert.False(main.HasPendingChanges);

        await Load();
        Assert.Empty(main.Warnings);
        Assert.Single(main.Catalog.AllRows, candidate => candidate.Title == "Halle couverte");
    }

    [Fact]
    public async Task Un_nom_deja_propose_est_coche_au_lieu_d_etre_ajoute_deux_fois()
    {
        await Load();
        var group = Create().PartnerGroups[0];
        group.NewName = "Atelier Dupont";
        group.AddNameCommand.Execute(null);
        group.Items[0].IsSelected = false;

        group.NewName = "atelier dupont";
        group.AddNameCommand.Execute(null);

        Assert.True(Assert.Single(group.Items).IsSelected);
    }

    private ProjectEditorViewModel Create()
    {
        main.CreateProjectCommand.Execute(null);
        return main.Editor!;
    }
}
