using WebsiteContentManager.Application.Editing;
using WebsiteContentManager.Domain.Affaires;
using WebsiteContentManager.Domain.Catalog;

namespace WebsiteContentManager.Application.Tests;

public sealed class DraftFactoryTests
{
    [Fact]
    public void Une_affaire_jamais_publiee_est_preremplie_depuis_la_base()
    {
        var archi = TestData.Partner(1, "Atelier A", PartnerRole.Architect);
        var secret = TestData.Partner(2, "Société discrète", PartnerRole.Contractor, allowed: false);
        var draft = DraftFactory.Create(new CatalogEntry(TestData.Affaire(null, archi, secret), null));

        Assert.Equal("Collège Public MELESSE", draft.Title);
        Assert.Equal("12 000 000 €", draft.Cost);
        Assert.Equal("EXE", draft.Mission);
        Assert.True(draft.Published);
        Assert.NotNull(draft.Location);
        // Société sans accord de diffusion : jamais proposée.
        var partner = Assert.Single(draft.Partners);
        Assert.Equal("Atelier A", partner.Name);
        Assert.True(partner.Selected);
    }

    [Fact]
    public void Le_contenu_saisi_dans_OST_Gestion_est_repris()
    {
        var archi = TestData.Partner(1, "Atelier A", PartnerRole.Architect);
        var moa = TestData.Partner(3, "Département 35", PartnerRole.Owner);
        var legacy = new LegacyWebContent("Collège MELESSE (35)", "Description d'origine", "APD/PRO + EXE", true, false, new HashSet<int> { 3 });
        var draft = DraftFactory.Create(new CatalogEntry(TestData.Affaire(legacy, archi, moa), null));

        Assert.Equal("Collège MELESSE (35)", draft.Title);
        Assert.Equal("Description d'origine", draft.Description);
        Assert.Equal("APD/PRO + EXE", draft.Mission);
        Assert.Equal(new[] { "Département 35" }, draft.Partners.Where(p => p.Selected).Select(p => p.Name));
    }

    [Fact]
    public void Un_projet_en_ligne_garde_son_contenu_et_propose_les_autres_partenaires()
    {
        var affaire = TestData.Affaire(null, TestData.Partner(1, "Atelier A", PartnerRole.Architect), TestData.Partner(3, "Département 35", PartnerRole.Owner));
        var draft = DraftFactory.Create(new CatalogEntry(affaire, TestData.Project(affaire.Code, "ATELIER A", "Studio B")));

        Assert.Equal("Collège MELESSE", draft.Title);
        Assert.Null(draft.Cover);
        Assert.Single(draft.Gallery);
        var architects = draft.Partners.Where(p => p.Role == PartnerRole.Architect).ToList();
        Assert.Equal(2, architects.Count);
        Assert.All(architects, p => Assert.True(p.Selected));
        Assert.True(architects[0].FromDatabase); // même société, casse différente
        Assert.False(architects[1].FromDatabase); // nom saisi sur le site
        var owner = Assert.Single(draft.Partners, p => p.Role == PartnerRole.Owner);
        Assert.False(owner.Selected);
    }
}
