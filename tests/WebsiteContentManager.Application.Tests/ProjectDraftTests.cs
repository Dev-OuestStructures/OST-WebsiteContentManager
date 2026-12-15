using WebsiteContentManager.Application.Editing;
using WebsiteContentManager.Domain.Affaires;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Application.Tests;

public sealed class ProjectDraftTests
{
    private static readonly DraftImage First = new DraftImage.Online(new ImageRef("a", "https://site/a.jpg"));
    private static readonly DraftImage Second = new DraftImage.Online(new ImageRef("b", "https://site/b.jpg"));

    private static ProjectDraft Draft() => new()
    {
        Title = "Collège",
        Year = 2024,
        Gallery = [First, Second],
        Types = new HashSet<string> { "scolaire", "bureaux" },
        Partners = [new PartnerChoice("Atelier Sud", PartnerRole.Architect, true, true)],
        Location = new GeoPoint(48.1, -1.6),
    };

    [Fact]
    public void Deux_brouillons_de_meme_contenu_ne_different_pas() => Assert.Empty(
        (Draft() with { Types = new HashSet<string> { "bureaux", "scolaire" } }).ChangesFrom(Draft()));

    [Fact]
    public void Chaque_rubrique_modifiee_est_nommee_une_fois()
    {
        var modified = Draft() with
        {
            Title = "Collège Public",
            Published = false,
            Gallery = [Second, First],
            Cover = Second,
            Materials = new HashSet<string> { "bois" },
            Types = new HashSet<string>(),
            Partners = [new PartnerChoice("Atelier Sud", PartnerRole.Architect, false, true)],
            Location = null,
        };

        Assert.Equal(
            ["Titre", "Visibilité", "Image principale", "Photos", "Catégories", "Partenaires", "Localisation"],
            modified.ChangesFrom(Draft()));
    }

    [Fact]
    public void Un_partenaire_propose_mais_pas_coche_ne_compte_pas() => Assert.Empty(
        (Draft() with { Partners = [.. Draft().Partners, new PartnerChoice("Autre", PartnerRole.Owner, false, true)] }).ChangesFrom(Draft()));
}
