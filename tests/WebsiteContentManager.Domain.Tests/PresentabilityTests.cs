using WebsiteContentManager.Domain.Catalog;

namespace WebsiteContentManager.Domain.Tests;

public sealed class PresentabilityTests
{
    [Theory]
    [InlineData(false, 3, true, 2, PresentabilityLevel.Nulle)]
    [InlineData(true, 0, true, 2, PresentabilityLevel.Mauvaise)]
    [InlineData(true, 2, false, 2, PresentabilityLevel.Moyenne)]
    [InlineData(true, 2, true, 0, PresentabilityLevel.Moyenne)]
    [InlineData(true, 1, true, 1, PresentabilityLevel.Bonne)]
    [InlineData(true, 2, true, 1, PresentabilityLevel.Excellente)]
    public void Reprend_la_regle_d_OST_Gestion(bool title, int images, bool description, int partners, PresentabilityLevel expected) =>
        Assert.Equal(expected, Presentability.Evaluate(new PresentabilityFacts(title, images, description, partners, HasLocation: true)));

    [Fact]
    public void Liste_ce_qui_manque_du_plus_important_au_moins_important()
    {
        var missing = Presentability.MissingItems(new PresentabilityFacts(false, 0, false, 0, false));
        Assert.Equal(5, missing.Count);
        Assert.StartsWith("Donner un titre", missing[0]);
    }

    [Fact]
    public void Une_affaire_absente_du_site_est_notee_avec_son_contenu_OST_Gestion()
    {
        var entry = new CatalogEntry(TestData.Affaire(legacy: TestData.Legacy("Titre", "Texte", 4)), project: null);
        Assert.Equal(WebStatus.Absent, entry.Status);
        Assert.Equal(PresentabilityLevel.Mauvaise, entry.Rating); // pas encore d'image en ligne
    }

    [Fact]
    public void Une_ligne_a_une_affaire_un_projet_ou_les_deux() =>
        Assert.Throws<ArgumentException>(() => new CatalogEntry(null, null));
}
