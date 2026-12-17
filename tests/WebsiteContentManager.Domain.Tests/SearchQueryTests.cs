using WebsiteContentManager.Domain.Matching;

namespace WebsiteContentManager.Domain.Tests;

public sealed class SearchQueryTests
{
    private static readonly string Key = SearchQuery.KeyOf("21-407", "Collège", "MELESSE", 2021);

    [Theory]
    [InlineData("college")]
    [InlineData("MELESSE coll")]
    [InlineData("2021 407")]
    [InlineData("  Collège,  Melesse ")]
    public void Chaque_mot_doit_se_retrouver_sans_tenir_compte_des_accents_ni_de_la_casse(string text) =>
        Assert.True(SearchQuery.Parse(text).Matches(Key));

    [Fact]
    public void Un_mot_absent_suffit_a_ecarter_la_ligne() =>
        Assert.False(SearchQuery.Parse("college rennes").Matches(Key));

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    public void Une_recherche_vide_garde_tout(string? text)
    {
        var query = SearchQuery.Parse(text);
        Assert.True(query.IsEmpty);
        Assert.True(query.Matches(Key));
    }
}
