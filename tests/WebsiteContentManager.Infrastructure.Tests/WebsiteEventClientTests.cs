using System.Net;
using System.Text;
using WebsiteContentManager.Application.Abstractions;
using WebsiteContentManager.Infrastructure.Website;

namespace WebsiteContentManager.Infrastructure.Tests;

public sealed class WebsiteEventClientTests
{
    [Fact]
    public async Task Lit_les_versions_et_ignore_les_signaux_reguliers()
    {
        // Forme exacte des messages envoyés par NestJS.
        var site = new FakeSite(HttpStatusCode.OK,
            "\nevent: catalogue\nid: 1\ndata: {\"version\":\"abc\"}\n\nevent: ping\nid: 2\ndata: {}\n\nevent: diaporama\nid: 3\ndata: {\"version\":\"def\"}\n\n");

        Assert.Equal(
            [new WebsiteChange(WebsiteContent.Projects, "abc"), new WebsiteChange(WebsiteContent.HomeCarousel, "def")],
            await Listen(site));
        Assert.Equal("https://site/api/v1/evenements", site.Request?.RequestUri?.ToString());
        Assert.Equal("Bearer jeton", site.Request?.Headers.Authorization?.ToString());
    }

    [Fact]
    public async Task Explique_qu_un_site_trop_ancien_n_annonce_rien()
    {
        var error = await Assert.ThrowsAsync<WebsiteApiException>(() => Listen(new FakeSite(HttpStatusCode.NotFound, "{}")));

        Assert.Contains("pas encore", error.Message, StringComparison.Ordinal);
    }

    private static async Task<List<WebsiteChange>> Listen(FakeSite site)
    {
        using var http = new HttpClient(site);
        var client = new WebsiteEventClient(http, new WebsiteOptions { BaseUrl = new Uri("https://site/"), ApiToken = "jeton" });
        var versions = new List<WebsiteChange>();
        await foreach (var version in client.ListenAsync(CancellationToken.None))
        {
            versions.Add(version);
        }

        return versions;
    }

    private sealed class FakeSite(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "text/event-stream") });
        }
    }
}
