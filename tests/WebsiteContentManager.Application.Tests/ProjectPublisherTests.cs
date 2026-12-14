using WebsiteContentManager.Application.Editing;
using WebsiteContentManager.Domain.Catalog;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Application.Tests;

public sealed class ProjectPublisherTests
{
    private readonly FakeWebsite website = new();
    private readonly ProjectPublisher publisher;

    public ProjectPublisherTests() => publisher = new ProjectPublisher(website, new FakeImageReader(), new FakeImageProcessor());

    [Fact]
    public async Task Une_nouvelle_affaire_est_creee_avec_ses_images_et_son_numero()
    {
        var entry = new CatalogEntry(TestData.Affaire(), null);
        var photo = new DraftImage.Local(@"X:\photo.jpg");
        var draft = DraftFactory.Create(entry) with { Gallery = [photo], Cover = photo };

        var project = await publisher.PublishAsync(entry, draft, null, CancellationToken.None);

        Assert.Equal("21-407", website.LastAffaireCode?.Value);
        Assert.Equal(3, website.Uploaded.Count); // photo, vignette, en-tête
        Assert.Single(project.Content.Gallery);
        Assert.NotEqual(project.Content.Thumbnail, project.Content.Hero);
        Assert.Empty(website.Discarded);
    }

    [Fact]
    public async Task Un_projet_existant_garde_son_image_principale_si_elle_n_a_pas_change()
    {
        var current = TestData.Project();
        var entry = new CatalogEntry(null, current);
        var draft = DraftFactory.Create(entry) with { Title = "Nouveau titre" };

        await publisher.PublishAsync(entry, draft, null, CancellationToken.None);

        Assert.Equal("college-melesse", website.LastUpdatedSlug);
        Assert.Empty(website.Uploaded);
        Assert.Equal(current.Content.Thumbnail, website.LastContent!.Thumbnail);
        Assert.Equal(current.Content.Gallery, website.LastContent.Gallery);
        Assert.Equal("Nouveau titre", website.LastContent.Title);
    }

    [Fact]
    public async Task En_cas_d_echec_les_images_envoyees_sont_retirees_du_site()
    {
        website.FailOnSave = true;
        var entry = new CatalogEntry(TestData.Affaire(), null);
        var photo = new DraftImage.Local(@"X:\photo.jpg");
        var draft = DraftFactory.Create(entry) with { Gallery = [photo], Cover = photo };

        await Assert.ThrowsAsync<InvalidOperationException>(() => publisher.PublishAsync(entry, draft, null, CancellationToken.None));
        Assert.Equal(website.Uploaded.OrderBy(i => i.Ref), website.Discarded.OrderBy(i => i.Ref));
    }

    [Fact]
    public async Task Un_brouillon_invalide_n_envoie_rien()
    {
        var entry = new CatalogEntry(TestData.Affaire(), null);
        var draft = DraftFactory.Create(entry) with { Title = " " };

        var error = await Assert.ThrowsAsync<DraftInvalidException>(() => publisher.PublishAsync(entry, draft, null, CancellationToken.None));
        Assert.Contains("Le titre est obligatoire.", error.Errors);
        Assert.Contains(error.Errors, message => message.Contains("image principale"));
        Assert.Empty(website.Uploaded);
    }

    [Fact]
    public void Le_contenu_publie_ne_garde_que_les_partenaires_coches_par_role()
    {
        var draft = new ProjectDraft
        {
            Title = " Titre ",
            Year = 2024,
            Mission = " ",
            Partners =
            [
                new PartnerChoice("A", Domain.Affaires.PartnerRole.Architect, true, true),
                new PartnerChoice("B", Domain.Affaires.PartnerRole.Architect, false, true),
                new PartnerChoice("C", Domain.Affaires.PartnerRole.Owner, true, true),
            ],
        };
        var thumbnail = new ImageRef("t", "u");
        var content = ProjectPublisher.BuildContent(draft, [], thumbnail, null);

        Assert.Equal("Titre", content.Title);
        Assert.Null(content.Mission);
        Assert.Equal(new[] { "A" }, content.Architects);
        Assert.Equal(new[] { "C" }, content.Owners);
        Assert.Empty(content.Contractors);
    }

    [Fact]
    public void Le_cout_est_affiche_a_la_francaise() =>
        Assert.Equal("41 000 000 €", CostFormatter.Format(41_000_000));
}
