using WebsiteContentManager.Domain.Matching;

namespace WebsiteContentManager.Domain.Tests;

public sealed class ProjectMatcherTests
{
    private readonly ProjectMatcher matcher = new();

    [Fact]
    public void Le_titre_web_d_OST_Gestion_identique_est_un_rapprochement_sur()
    {
        var affaire = TestData.Affaire(name: "Collège", legacy: TestData.Legacy("Collège Public MELESSE (35)"));
        var proposal = Assert.Single(matcher.Propose([TestData.Project("Collège public Melesse (35)")], [affaire]));
        Assert.Equal(MatchConfidence.Certain, proposal.Confidence);
        Assert.Same(affaire, proposal.Affaire);
    }

    [Fact]
    public void Les_mots_communs_et_l_annee_designent_l_affaire_la_plus_proche()
    {
        var right = TestData.Affaire(code: "22-537", name: "Vélodrome", city: "LOUDEAC", year: 2022);
        var wrong = TestData.Affaire(code: "19-100", name: "Gymnase", city: "LOUDEAC", year: 2019);
        var proposal = Assert.Single(matcher.Propose([TestData.Project("Vélodrome LOUDEAC (35)", year: 2022)], [wrong, right]));
        Assert.Same(right, proposal.Affaire);
        Assert.Contains("même année", proposal.Reason);
    }

    [Fact]
    public void Rien_n_est_propose_sans_ressemblance_suffisante() =>
        Assert.Empty(matcher.Propose([TestData.Project("Musée Dobrée NANTES")], [TestData.Affaire()]));

    [Fact]
    public void Une_affaire_n_est_proposee_qu_une_fois_au_projet_le_plus_ressemblant()
    {
        var affaire = TestData.Affaire(name: "Collège Public", city: "MELESSE");
        var proposals = matcher.Propose(
            [TestData.Project("Collège MELESSE", position: 0), TestData.Project("Collège Public MELESSE", position: 1)],
            [affaire]);
        var proposal = Assert.Single(proposals);
        Assert.Equal("Collège Public MELESSE", proposal.Project.Content.Title);
    }

    [Fact]
    public void La_normalisation_ignore_accents_casse_et_ponctuation() =>
        Assert.Equal("ecole bd davout paris 75", TextNormalizer.Normalize("École Bd. DAVOUT – PARIS (75)"));
}
