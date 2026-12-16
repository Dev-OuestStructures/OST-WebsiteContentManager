using System.Net;
using System.Text;
using WebsiteContentManager.Application.Abstractions;
using WebsiteContentManager.Infrastructure.Website;

namespace WebsiteContentManager.Infrastructure.Tests;

/// <summary>Clé API saisie dans l'application (chiffrée par Windows).</summary>
public sealed class WebsiteKeyTests : IDisposable
{
    private const string Configured = "cle-de-la-configuration-0123456789";
    private const string Entered = "cle-saisie-dans-l-application-9876";

    private readonly string folder = Path.Combine(Path.GetTempPath(), $"ost-cle-{Guid.NewGuid():N}");
    private readonly FakeSite site = new();

    private string KeyFile => Path.Combine(folder, "cle-api.dat");

    public void Dispose()
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task Une_cle_acceptee_par_le_site_est_utilisee_et_gardee_chiffree()
    {
        var options = Options(Configured);
        var key = Key(options);
        Assert.Equal((WebsiteKeyOrigin.Configuration, "6789", false), (key.Origin, key.Ending, key.CanRestore));

        await key.ChangeAsync($"  {Entered}\r\n", CancellationToken.None);

        Assert.Equal($"GET https://site/api/v1/projets Bearer {Entered}", site.Request);
        Assert.Equal(Entered, options.ApiToken);
        Assert.Equal((WebsiteKeyOrigin.User, "9876", true), (key.Origin, key.Ending, key.CanRestore));
        Assert.DoesNotContain(Entered, Encoding.UTF8.GetString(File.ReadAllBytes(KeyFile)), StringComparison.Ordinal);

        // Ouverture suivante : la clé saisie passe avant la configuration, jusqu'à ce qu'on l'oublie.
        var reopened = Options(Configured);
        var sameKey = Key(reopened);
        Assert.Equal(Entered, reopened.ApiToken);
        sameKey.Restore();
        Assert.Equal((Configured, false), (reopened.ApiToken, File.Exists(KeyFile)));
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "refuse cette clé")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "API désactivée")]
    [InlineData(null, "ne répond pas")]
    public async Task Une_cle_non_verifiee_laisse_l_ancienne_en_place(HttpStatusCode? status, string expected)
    {
        site.Status = status;
        var options = Options(Configured);

        var error = await Assert.ThrowsAnyAsync<Exception>(() => Key(options).ChangeAsync(Entered, CancellationToken.None));

        Assert.Contains(expected, error.Message, StringComparison.Ordinal);
        Assert.Equal((Configured, false), (options.ApiToken, File.Exists(KeyFile)));
    }

    [Fact]
    public async Task Un_mauvais_copier_coller_n_est_pas_envoye_au_site()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => Key(Options(Configured)).ChangeAsync("clé en deux mots", CancellationToken.None));
        Assert.Null(site.Request);
    }

    [Fact]
    public void Un_fichier_illisible_laisse_la_cle_de_la_configuration()
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(KeyFile, "fichier d'un autre poste");
        var options = Options(Configured);

        Assert.Equal((WebsiteKeyOrigin.Configuration, Configured), (Key(options).Origin, options.ApiToken));
        Assert.Equal(WebsiteKeyOrigin.None, Key(Options(string.Empty)).Origin);
    }

    private static WebsiteOptions Options(string token) => new() { BaseUrl = new Uri("https://site/"), ApiToken = token };

    private WebsiteKey Key(WebsiteOptions options) =>
        new(new WebsiteApi(new HttpClient(site, disposeHandler: false), options), new ApiKeyStore(options, KeyFile));

    /// <summary>Status null : site injoignable.</summary>
    private sealed class FakeSite : HttpMessageHandler
    {
        public HttpStatusCode? Status { get; set; } = HttpStatusCode.OK;
        public string? Request { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = $"{request.Method} {request.RequestUri} {request.Headers.Authorization}";
            return Status is { } status
                ? Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent("""{"message":"API désactivée"}""", Encoding.UTF8, "application/json") })
                : throw new HttpRequestException("No such host is known.");
        }
    }
}
