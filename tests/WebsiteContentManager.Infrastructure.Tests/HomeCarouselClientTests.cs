using System.Net;
using System.Text;
using WebsiteContentManager.Domain.Website;
using WebsiteContentManager.Infrastructure.Website;

namespace WebsiteContentManager.Infrastructure.Tests;

public sealed class HomeCarouselClientTests
{
    private const string Answer =
        """{"version":"abc","maxSlides":12,"visible":true,"slides":[{"title":"Feval","path":"/projet/feval/","imageSrc":"/uploads/site/1.jpg"}]}""";

    [Fact]
    public async Task Lit_le_diaporama_et_complete_les_adresses_des_photos()
    {
        var carousel = await Client(new FakeSite(HttpStatusCode.OK, Answer)).GetCarouselAsync(CancellationToken.None);

        Assert.True(carousel.IsVisible);
        Assert.Equal((12, "abc", "https://site/"), (carousel.MaxSlides, carousel.Version, carousel.PageUrl));
        Assert.Equal(
            new HomeSlide("Feval", "/projet/feval/", new ImageRef("/uploads/site/1.jpg", "https://site/uploads/site/1.jpg")),
            Assert.Single(carousel.Slides));
    }

    [Fact]
    public async Task Enregistre_avec_la_version_de_depart()
    {
        var site = new FakeSite(HttpStatusCode.OK, Answer);

        await Client(site).SaveCarouselAsync(
            false, [new HomeSlide("Feval", "/projet/feval/", new ImageRef("/uploads/site/1.jpg", "https://site/uploads/site/1.jpg"))],
            "v0", CancellationToken.None);

        Assert.Equal("PUT https://site/api/v1/accueil/diaporama", site.Request);
        Assert.Equal(
            """{"visible":false,"slides":[{"title":"Feval","path":"/projet/feval/","imageSrc":"/uploads/site/1.jpg"}],"previousVersion":"v0"}""",
            site.Body);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, "{}", "mise à jour")]
    [InlineData(HttpStatusCode.Conflict, """{"message":"Modifié par un collègue."}""", "Modifié par un collègue.")]
    public async Task Explique_les_refus_du_site(HttpStatusCode status, string body, string expected)
    {
        var error = await Assert.ThrowsAsync<WebsiteApiException>(
            () => Client(new FakeSite(status, body)).SaveCarouselAsync(true, [], "v0", CancellationToken.None));

        Assert.Contains(expected, error.Message, StringComparison.Ordinal);
    }

    private static HomeCarouselClient Client(FakeSite site) =>
        new(new WebsiteApi(new HttpClient(site), new WebsiteOptions { BaseUrl = new Uri("https://site/"), ApiToken = "jeton" }));

    private sealed class FakeSite(HttpStatusCode status, string answer) : HttpMessageHandler
    {
        public string? Request { get; private set; }
        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = $"{request.Method} {request.RequestUri}";
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent(answer, Encoding.UTF8, "application/json") };
        }
    }
}
