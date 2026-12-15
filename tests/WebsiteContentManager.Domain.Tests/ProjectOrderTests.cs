using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Domain.Tests;

public sealed class ProjectOrderTests
{
    private static ProjectOrder Order() => new(["a", "b", "c", "d"]);

    [Theory]
    [InlineData("a", "c", false, "b,a,c,d")]
    [InlineData("a", "c", true, "b,c,a,d")]
    [InlineData("d", "b", false, "a,d,b,c")]
    [InlineData("d", "a", true, "a,d,b,c")]
    [InlineData("a", "d", true, "b,c,d,a")]
    public void Place_un_projet_avant_ou_apres_un_autre(string slug, string target, bool after, string expected)
    {
        var order = Order();

        Assert.True(order.MoveNextTo(slug, target, after));
        Assert.Equal(expected, string.Join(',', order.Current));
        Assert.Equal("a,b,c,d", string.Join(',', order.Saved));
        Assert.Equal(1, order.PendingMoves);
    }

    [Fact]
    public void Deposer_a_la_meme_place_ne_change_rien()
    {
        var order = Order();

        Assert.False(order.MoveNextTo("b", "a", after: true));
        Assert.False(order.MoveNextTo("b", "c", after: false));
        Assert.False(order.MoveNextTo("b", "b", after: true));
        Assert.False(order.MoveTo("inconnu", 0));
        Assert.False(order.IsModified);
    }

    [Fact]
    public void Le_rang_demande_est_borne()
    {
        var order = Order();

        Assert.True(order.MoveTo("b", 99));
        Assert.Equal(3, order.PositionOf("b"));
        Assert.True(order.MoveTo("b", -5));
        Assert.Equal(0, order.PositionOf("b"));
    }

    [Fact]
    public void Annule_un_deplacement_puis_tout()
    {
        var order = Order();
        order.MoveTo("a", 3);
        order.MoveTo("b", 2);

        Assert.True(order.Undo());
        Assert.Equal("b,c,d,a", string.Join(',', order.Current));

        order.Reset();
        Assert.Equal(order.Saved, order.Current);
        Assert.False(order.IsModified);
        Assert.False(order.Undo());
    }

    [Fact]
    public void Revenir_a_l_ordre_du_site_efface_les_modifications()
    {
        var order = Order();
        order.MoveTo("a", 1);
        order.MoveTo("a", 0);

        Assert.False(order.IsModified);
    }

    [Fact]
    public void Un_projet_cree_entre_temps_conserve_les_deplacements()
    {
        var order = Order();
        order.MoveTo("d", 0);
        order.Insert("nouveau", 0);

        Assert.Equal("nouveau,d,a,b,c", string.Join(',', order.Current));
        Assert.Equal("nouveau,a,b,c,d", string.Join(',', order.Saved));
        order.Undo();
        Assert.Equal(order.Saved, order.Current);
    }

    [Fact]
    public void Les_deplacements_sont_rejoues_sur_le_nouvel_ordre_du_site()
    {
        var order = Order();
        order.MoveNextTo("d", "b", after: false);
        order.MoveTo("c", 0);

        // Entre-temps sur le site : « nouveau » ajouté en tête, « a » descendu en dernier.
        var rebased = order.RebasedOn(["nouveau", "b", "c", "d", "a"]);

        Assert.Equal("nouveau,b,c,d,a", string.Join(',', rebased.Saved));
        // « d » suit « a », son voisin d'arrivée ; « c » était placé en tête.
        Assert.Equal("c,nouveau,b,a,d", string.Join(',', rebased.Current));
        Assert.Equal(2, rebased.PendingMoves);
    }

    [Fact]
    public void Un_deplacement_de_projet_supprime_est_ignore()
    {
        var order = Order();
        order.MoveTo("d", 0);

        var rebased = order.RebasedOn(["a", "b", "c"]);

        Assert.Equal("a,b,c", string.Join(',', rebased.Current));
        Assert.False(rebased.IsModified);
    }

    [Fact]
    public void Enregistrer_fait_de_l_ordre_envoye_la_reference()
    {
        var order = Order();
        order.MoveTo("d", 0);
        order.MarkSaved([.. order.Current]);

        Assert.False(order.IsModified);
        Assert.Equal("d,a,b,c", string.Join(',', order.Saved));
    }
}
