using WebsiteContentManager.Domain.Affaires;
using WebsiteContentManager.Infrastructure.Database;

namespace WebsiteContentManager.Infrastructure.Tests;

public sealed class LegacyWebContentParserTests
{
    [Fact]
    public void Lit_l_etiquette_d_OST_Gestion()
    {
        Assert.Equal((AffaireKind.Execution, 123), LegacyWebContentParser.ParseTags("type:champs_web_execution;id_projet:123")!.Value);
        Assert.Equal((AffaireKind.Conception, 7), LegacyWebContentParser.ParseTags("type:champs_web_conception;id_projet:7")!.Value);
        Assert.Null(LegacyWebContentParser.ParseTags("type:autre;id:1"));
    }

    [Fact]
    public void Lit_le_JSON_y_compris_les_nombres_ecrits_en_texte()
    {
        var content = LegacyWebContentParser.ParseContent(
            """{"titre":"Collège MELESSE","description":"Texte","afficher":"1","featured":0,"highlight":12,"partenaires":[4,8,-1],"mission":"EXE"}""");

        Assert.NotNull(content);
        Assert.Equal("Collège MELESSE", content.Title);
        Assert.True(content.Displayed);
        Assert.True(content.Featured); // valorisation ≥ 10 = tête d'affiche dans OST-Gestion
        Assert.Equal(new[] { 4, 8 }, content.VisiblePartnerIds.Order());
        Assert.Equal("EXE", content.Mission);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{ pas du json")]
    public void Un_contenu_absent_ou_abime_est_ignore(string? json) => Assert.Null(LegacyWebContentParser.ParseContent(json));
}
