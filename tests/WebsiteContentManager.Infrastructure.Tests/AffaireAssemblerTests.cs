using WebsiteContentManager.Domain.Affaires;
using WebsiteContentManager.Infrastructure.Database;

namespace WebsiteContentManager.Infrastructure.Tests;

public sealed class AffaireAssemblerTests
{
    private static readonly SocieteRow Architecte = new(1, "Atelier A", null, 1, true, "Architecte");
    private static readonly SocieteRow Moa = new(3, "Département 35", "Conseil général 35", 3, true, "Maître d'ouvrage");
    private static readonly SocieteRow Bet = new(9, "BET Fluides", null, 5, false, "Bureau d'études");

    private static AffaireRow Row(string kind = "execution", int id = 10, string? others = null) => new(
        kind, id, Number: 407, Year: 2021, CreatedAt: null, Name: " Collège Public ", City: "MELESSE",
        Geolocation: "48.2, -1.7", Cost: 12_000_000, InvoicedRatio: 0.5, OtherPartners: others,
        Architect: 1, Architect2: null, Owner: null, Owner2: null, Contractor: null, Contractor2: null);

    private static AffaireAssembler Assembler(params WebContentRow[] contents) =>
        new([Architecte, Moa, Bet], [new LinkRow(10, 55)], contents);

    [Fact]
    public void Numerote_et_nettoie_les_affaires()
    {
        var execution = Assert.Single(Assembler().Assemble([Row()]));
        Assert.Equal("21-407", execution.Code.Value);
        Assert.Equal("Collège Public", execution.Name);
        Assert.True(execution.HasLinkedAffaire);
        Assert.True(execution.IsWorkInProgress);
        Assert.NotNull(execution.Location);

        var conception = Assert.Single(Assembler().Assemble([Row("conception", id: 55)]));
        Assert.Equal("P0407", conception.Code.Value);
        Assert.True(conception.HasLinkedAffaire);
    }

    [Fact]
    public void Retrouve_les_autres_intervenants_par_leur_nom_ou_ancien_nom()
    {
        var affaire = Assert.Single(Assembler().Assemble([Row(others: "conseil GÉNÉRAL 35 ; BET Fluides; Inconnu")]));
        Assert.Equal(new[] { "Atelier A", "Département 35", "BET Fluides" }, affaire.Partners.Select(p => p.Name));
        Assert.Equal(PartnerRole.Owner, affaire.Partners[1].Role);
        Assert.False(affaire.Partners[1].IsMain);
        Assert.False(affaire.Partners[2].AllowedOnWebsite);
    }

    [Fact]
    public void Rattache_le_contenu_web_d_OST_Gestion()
    {
        var affaire = Assert.Single(Assembler(new WebContentRow("type:champs_web_execution;id_projet:10", """{"titre":"Collège MELESSE"}"""))
            .Assemble([Row()]));
        Assert.Equal("Collège MELESSE", affaire.LegacyContent?.Title);
    }

    [Fact]
    public void Ecarte_les_affaires_impossibles_a_numeroter() =>
        Assert.Empty(Assembler().Assemble([Row() with { Year = null }]));
}
