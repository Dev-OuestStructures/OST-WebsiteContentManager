using WebsiteContentManager.Domain.Affaires;

namespace WebsiteContentManager.Domain.Tests;

public sealed class AffaireTests
{
    [Theory]
    [InlineData("21-487")]
    [InlineData("P1540")]
    [InlineData(" 26-223 ")]
    public void AffaireCode_accepte_les_numeros_d_execution_et_de_conception(string text)
    {
        Assert.True(AffaireCode.TryParse(text, out var code));
        Assert.Equal(text.Trim(), code!.Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("21487")]
    [InlineData("X1540")]
    [InlineData("21-487; DROP TABLE")]
    public void AffaireCode_refuse_le_reste(string text) => Assert.False(AffaireCode.TryParse(text, out _));

    [Fact]
    public void AffaireCode_est_construit_comme_dans_OST_Gestion()
    {
        Assert.Equal("21-007", AffaireCode.ForExecution(2021, 7).Value);
        Assert.Equal("P0042", AffaireCode.ForConception(42).Value);
        Assert.Equal(AffaireCode.Parse("21-487"), AffaireCode.ForExecution(2021, 487));
    }

    [Theory]
    [InlineData("48.1173, -1.6778", 48.1173, -1.6778)]
    [InlineData("48.1173,-1.6778", 48.1173, -1.6778)]
    public void GeoPoint_lit_la_geolocalisation_de_la_base(string text, double lat, double lng) =>
        Assert.Equal(new GeoPoint(lat, lng), GeoPoint.TryParse(text));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Rennes")]
    [InlineData("200, 10")]
    public void GeoPoint_ignore_les_valeurs_inexploitables(string? text) => Assert.Null(GeoPoint.TryParse(text));

    [Fact]
    public void Le_titre_propose_reprend_le_titre_web_d_OST_Gestion_sinon_nom_et_ville()
    {
        Assert.Equal("Collège Public MELESSE", TestData.Affaire().SuggestedWebTitle);
        Assert.Equal("Collège MELESSE (35)", TestData.Affaire(legacy: TestData.Legacy("Collège MELESSE (35)")).SuggestedWebTitle);
        Assert.Equal("Collège Public MELESSE", TestData.Affaire(legacy: TestData.Legacy(LegacyWebContent.UntitledPlaceholder)).SuggestedWebTitle);
    }

    [Fact]
    public void La_ville_perd_son_arrondissement() =>
        Assert.Equal("PARIS", TestData.Affaire(city: "PARIS 75").CityWithoutDistrict);

    [Fact]
    public void La_mission_par_defaut_depend_du_type_et_du_lien()
    {
        Assert.Equal("EXE", TestData.Affaire().DefaultMission);
        Assert.Equal("APD/PRO", TestData.Affaire(code: "P1540").DefaultMission);
        Assert.Equal("APD/PRO + EXE", (TestData.Affaire() with { HasLinkedAffaire = true }).DefaultMission);
    }

    [Fact]
    public void Un_chantier_facture_a_moins_de_90_pourcent_est_en_cours()
    {
        Assert.True((TestData.Affaire() with { InvoicedRatio = 0.5 }).IsWorkInProgress);
        Assert.False((TestData.Affaire() with { InvoicedRatio = 0.95 }).IsWorkInProgress);
    }
}
