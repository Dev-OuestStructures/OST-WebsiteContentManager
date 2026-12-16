using WebsiteContentManager.Application.Abstractions;
using WebsiteContentManager.Application.Editing;
using WebsiteContentManager.Desktop.ViewModels;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Desktop.Tests;

/// <summary>Diaporama de l'accueil : choix des projets, ordre, et changements venus du site.</summary>
public sealed class CarouselTests : MainWindowTests
{
    public CarouselTests()
    {
        Online("v1", Project(1, "a", gallery: ["a1", "a2"]), Project(2, "b"), Project(3, "c"), Hidden(Project(4, "d")));
        home.Carousel = Carousel("d1", Slide("a"), Slide("b"));
    }

    private CarouselViewModel Home => main.Carousel;

    [Fact]
    public async Task Seuls_les_projets_en_ligne_pas_encore_a_la_une_sont_proposes()
    {
        await Load();

        Home.Picker.Open();

        Assert.Equal(["c"], Home.Picker.Rows.Select(row => row.Slug));
        Assert.Equal(["a", "b"], Home.Slides.Select(slide => slide.Entry?.Project?.Slug));
        Assert.False(main.HasPendingChanges);
        Assert.True(Home.Picker.IsOpen);
        Home.Picker.Close();
        Assert.False(Home.Picker.IsOpen);
    }

    [Fact]
    public async Task Ajouter_et_glisser_un_projet_puis_enregistrer()
    {
        await Load();
        Home.Picker.Open();
        Home.Picker.Pick(Home.Picker.Rows[0]);
        Assert.Equal(["Projets à la une"], Home.Changes);
        Assert.True(main.HasPendingChanges);

        ((IReorderHost)Home).Reorder(Home.Slides[2], Home.Slides[0], after: false);
        Assert.Equal([1, 2, 3], Home.Slides.Select(slide => slide.Rank));
        main.SelectedTab = 1;
        main.SaveCommand.Execute(null);
        await Until(() => Home.SuccessMessage is not null);

        Assert.Equal(["/projet/c/", "/projet/a/", "/projet/b/"], home.Carousel.Slides.Select(slide => slide.Path));
        // La photo de la fiche est copiée, celles déjà en place sont gardées.
        Assert.Equal(["diapo-1", "a.jpg", "b.jpg"], home.Carousel.Slides.Select(slide => slide.Image.Ref));
        Assert.False(main.HasPendingChanges);
    }

    [Fact]
    public async Task L_ordre_se_change_dans_les_deux_sens_et_s_annule()
    {
        home.Carousel = Carousel("d1", Slide("a"), Slide("b"), Slide("c"));
        await Load();
        IReorderHost host = Home;

        host.Reorder(Home.Slides[0], Home.Slides[2], after: true);
        Assert.Equal(["/projet/b/", "/projet/c/", "/projet/a/"], Paths());
        Assert.Equal(["Ordre"], Home.Changes);

        Home.MoveUpCommand.Execute(null);
        Assert.Equal(["/projet/b/", "/projet/a/", "/projet/c/"], Paths());

        Home.ResetCommand.Execute(null);
        Assert.Equal(["/projet/a/", "/projet/b/", "/projet/c/"], Paths());
        Assert.False(Home.IsModified);
    }

    [Fact]
    public async Task Une_annonce_du_site_met_a_jour_le_diaporama()
    {
        using var closing = new CancellationTokenSource();
        await Load();
        var kept = Home.Slides[1];
        var following = main.FollowWebsiteAsync(closing.Token);

        home.Carousel = Carousel("d2", Slide("b", "Nouveau titre"), Slide("c"));
        events.Announce("d2", WebsiteContent.HomeCarousel);
        await Until(() => Home.Slides.Count == 2 && Home.Slides[0].Title == "Nouveau titre");

        Assert.Same(kept, Home.Slides[0]);
        Assert.Equal(["/projet/b/", "/projet/c/"], Paths());
        Assert.False(Home.IsModified);
        Assert.Equal(1, website.CatalogReads);

        var reads = home.Reads;
        events.Announce("d2", WebsiteContent.HomeCarousel);
        events.Announce("v1");
        await Until(() => main.IsLive);
        await closing.CancelAsync();
        await following;
        Assert.Equal(reads, home.Reads);
    }

    [Fact]
    public async Task Une_preparation_en_cours_demande_quelle_version_garder()
    {
        await Load();
        Home.Slides[0].Title = "Mon titre";
        // L'autre personne a retiré « b » et changé la photo de « a ».
        home.Carousel = Carousel("d2", Slide("a", image: "a-neuve.jpg"));
        await Load();

        Assert.True(Home.HasConflict);
        Assert.Equal("Mon titre", Home.Slides[0].Title);
        Assert.False(Home.SaveCommand.CanExecute(null));

        Home.KeepMineCommand.Execute(null);
        // Les photos retirées du site sont remplacées : la nouvelle de « a », celle de la fiche pour « b ».
        Assert.Equal(["a-neuve.jpg", "t"], Home.Slides.Select(slide => ((DraftImage.Online)slide.Image).Image.Ref));

        await Home.SaveCommand.ExecuteAsync(null);
        Assert.Empty(Home.Errors);
        Assert.Equal(["Mon titre", "Projet b"], home.Carousel.Slides.Select(slide => slide.Title));
    }

    [Fact]
    public async Task Prendre_la_version_du_site_abandonne_la_preparation()
    {
        await Load();
        Home.RemoveCommand.Execute(Home.Slides[0]);
        home.Carousel = Carousel("d2", Slide("c"));
        await Load();
        Assert.True(Home.HasConflict);

        Home.ResetCommand.Execute(null);

        Assert.Equal(["/projet/c/"], Paths());
        Assert.False(main.HasPendingChanges);
    }

    [Fact]
    public async Task Un_projet_masque_ou_supprime_est_signale()
    {
        home.Carousel = Carousel("d1", Slide("a"), Slide("d"), Slide("disparu"));
        await Load();

        Assert.Equal([false, true, true], Home.Slides.Select(slide => slide.HasWarning));
    }

    [Fact]
    public async Task Une_photo_de_la_fiche_ou_de_l_ordinateur_remplace_celle_de_la_diapositive()
    {
        await Load();
        var slide = Home.SelectedSlide!;
        Assert.Equal("/projet/a/", slide.Path);
        Assert.Equal(["a.jpg", "a1", "a2"], slide.Photos.Select(photo => ((DraftImage.Online)photo.Image).Image.Ref));

        slide.Photos[2].UseCommand.Execute(null);
        Assert.Equal(["Photos"], Home.Changes);

        Home.DropPhotos([@"X:\notes.txt", @"X:\façade.jpg"]);
        Assert.Equal(new DraftImage.Local(@"X:\façade.jpg"), slide.Image);
        Assert.True(slide.Photos.Single(photo => photo.Image == slide.Image).IsUsed);

        slide.Photos[0].UseCommand.Execute(null);
        Assert.False(Home.IsModified);
    }

    [Fact]
    public async Task Le_nombre_de_diapositives_est_limite_par_le_site()
    {
        home.Carousel = Carousel("d1", Slide("a"), Slide("b")) with { MaxSlides = 2 };
        await Load();

        Assert.False(Home.CanAdd);
        Home.RemoveCommand.Execute(null);
        Assert.True(Home.CanAdd);
    }

    [Fact]
    public async Task Un_site_trop_ancien_n_empeche_pas_de_gerer_les_projets()
    {
        home.Failure = "Le site doit être mis à jour.";
        await Load();

        Assert.False(Home.IsAvailable);
        Assert.Equal("Le site doit être mis à jour.", Home.UnavailableReason);
        Assert.Empty(main.Warnings);
        Assert.Equal(4, main.Catalog.AllRows.Count(row => row.IsOnWebsite));

        home.Failure = null;
        await Home.LoadCommand.ExecuteAsync(null);
        Assert.True(Home.IsAvailable);
        Assert.Null(Home.UnavailableReason);
    }

    private IEnumerable<string> Paths() => Home.Slides.Select(slide => slide.Path);

    private static WebProject Hidden(WebProject project) => project with { Content = project.Content with { Published = false } };

    private static HomeCarousel Carousel(string version, params HomeSlide[] slides) => new(true, slides, 12, version, "https://site/");

    private static HomeSlide Slide(string slug, string? title = null, string? image = null) => new(
        title ?? $"Projet {slug}", $"/projet/{slug}/", new ImageRef(image ?? $"{slug}.jpg", $"https://site/{image ?? slug}.jpg"));
}
