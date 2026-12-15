using WebsiteContentManager.Application.Abstractions;
using WebsiteContentManager.Application.Editing;
using WebsiteContentManager.Application.Home;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Application.Tests;

public sealed class CarouselTests
{
    private readonly FakeHome website = new();
    private readonly CarouselPublisher publisher;

    public CarouselTests() => publisher = new CarouselPublisher(website, new FakeImageReader(), new FakeImageProcessor());

    private static readonly HomeCarousel Current = new(true, [Slide("a"), Slide("b")], 3, "v1", "https://site/");
    private static readonly CarouselDraft Draft = CarouselDraft.From(Current);

    [Fact]
    public void Nomme_ce_qui_change()
    {
        var (a, b) = (Draft.Slides[0], Draft.Slides[1]);

        Assert.Empty(CarouselDraft.From(Current).ChangesFrom(Draft));
        Assert.Equal(["Affichage"], (Draft with { IsVisible = false }).ChangesFrom(Draft));
        Assert.Equal(["Ordre"], (Draft with { Slides = [b, a] }).ChangesFrom(Draft));
        Assert.Equal(["Projets à la une"], (Draft with { Slides = [b] }).ChangesFrom(Draft));
        Assert.Equal(["Ordre", "Titres"], (Draft with { Slides = [b, a with { Title = "Autre" }] }).ChangesFrom(Draft));
        Assert.Equal(["Photos"], (Draft with { Slides = [a with { Image = new DraftImage.Local("x.jpg") }, b] }).ChangesFrom(Draft));
    }

    [Fact]
    public void Deux_diapositives_vers_la_meme_page_peuvent_etre_echangees()
    {
        var first = Draft.Slides[0];
        var second = first with { Title = "Bis" };

        Assert.Equal(["Ordre"], (Draft with { Slides = [second, first] }).ChangesFrom(Draft with { Slides = [first, second] }));
    }

    [Fact]
    public async Task Seules_les_nouvelles_photos_sont_copiees()
    {
        // Photo d'une fiche projet : l'accueil doit en avoir sa propre copie.
        var added = new SlideDraft(" Nouveau ", "/projet/c/", new DraftImage.Online(new ImageRef("fiche", "https://site/fiche.jpg")));

        await publisher.PublishAsync(Current, Draft with { Slides = [added, .. Draft.Slides] }, null, CancellationToken.None);

        Assert.Equal("v1", website.PreviousVersion);
        Assert.Equal(["copie-1", "a", "b"], website.Saved.Select(slide => slide.Image.Ref));
        Assert.Equal("Nouveau", website.Saved[0].Title);
        Assert.Empty(website.Discarded);
    }

    [Fact]
    public async Task En_cas_d_echec_les_copies_sont_retirees()
    {
        website.FailOnSave = true;
        var draft = Draft with { Slides = [Draft.Slides[0] with { Image = new DraftImage.Local("x.jpg") }] };

        await Assert.ThrowsAsync<InvalidOperationException>(() => publisher.PublishAsync(Current, draft, null, CancellationToken.None));

        Assert.Equal(["copie-1"], website.Discarded.Select(image => image.Ref));
    }

    [Fact]
    public async Task Un_diaporama_invalide_n_envoie_rien()
    {
        var local = Draft.Slides[0] with { Title = " ", Image = new DraftImage.Local("x.jpg") };

        var error = await Assert.ThrowsAsync<DraftInvalidException>(() =>
            publisher.PublishAsync(Current, Draft with { Slides = [local, local, local, local] }, null, CancellationToken.None));

        Assert.Contains("3 diapositives au maximum.", error.Errors);
        Assert.Contains("Diapositive 1 : le titre est obligatoire.", error.Errors);
        Assert.Equal(0, website.Uploads);
    }

    private static HomeSlide Slide(string name) => new(name, $"/projet/{name}/", new ImageRef(name, $"https://site/{name}.jpg"));

    private sealed class FakeHome : IHomeCarouselGateway
    {
        public int Uploads { get; private set; }
        public bool FailOnSave { get; set; }
        public string? PreviousVersion { get; private set; }
        public IReadOnlyList<HomeSlide> Saved { get; private set; } = [];
        public List<ImageRef> Discarded { get; } = [];

        public Task<HomeCarousel> GetCarouselAsync(CancellationToken cancellationToken) => Task.FromResult(Current);

        public Task<HomeCarousel> SaveCarouselAsync(
            bool isVisible, IReadOnlyList<HomeSlide> slides, string previousVersion, CancellationToken cancellationToken)
        {
            if (FailOnSave)
            {
                throw new InvalidOperationException("refusé");
            }

            (Saved, PreviousVersion) = (slides, previousVersion);
            return Task.FromResult(Current with { IsVisible = isVisible, Slides = slides, Version = "v2" });
        }

        public Task<ImageRef> UploadSlideImageAsync(byte[] jpeg, CancellationToken cancellationToken)
        {
            Uploads++;
            return Task.FromResult(new ImageRef($"copie-{Uploads}", $"https://site/copie-{Uploads}.jpg"));
        }

        public Task DiscardSlideImageAsync(ImageRef image, CancellationToken cancellationToken)
        {
            Discarded.Add(image);
            return Task.CompletedTask;
        }
    }
}
