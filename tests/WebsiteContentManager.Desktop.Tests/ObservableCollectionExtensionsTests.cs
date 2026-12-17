using System.Collections.ObjectModel;
using WebsiteContentManager.Desktop.ViewModels;

namespace WebsiteContentManager.Desktop.Tests;

/// <summary>Déplacements et mise à jour sur place des listes affichées.</summary>
public sealed class ObservableCollectionExtensionsTests
{
    private static ObservableCollection<string> List(string items) => new(items.Split(','));

    [Theory]
    [InlineData("a", "c", true, "b,c,a,d")]
    [InlineData("a", "c", false, "b,a,c,d")]
    [InlineData("d", "a", false, "d,a,b,c")]
    [InlineData("d", "b", true, "a,b,d,c")]
    public void Deposer_place_l_element_juste_avant_ou_apres_la_cible(string item, string target, bool after, string expected)
    {
        var items = List("a,b,c,d");

        Assert.True(items.TryMoveNextTo(item, target, after));

        Assert.Equal(expected, string.Join(',', items));
    }

    [Theory]
    [InlineData("a", -1)]
    [InlineData("d", 4)]
    [InlineData("b", 1)]
    [InlineData("z", 0)]
    public void Un_deplacement_hors_de_la_liste_ou_sans_effet_est_refuse(string item, int target)
    {
        var items = List("a,b,c,d");

        Assert.False(items.TryMove(item, target));

        Assert.Equal("a,b,c,d", string.Join(',', items));
    }

    [Theory]
    [InlineData("a,b,c,d", "a,c,d")]
    [InlineData("a,b,c,d", "a,b,x,c,d")]
    [InlineData("a,b,c,d", "b,c,d,a")]
    [InlineData("a,b,c,d", "d,a,b,c")]
    [InlineData("a,b,c,d", "a,b,c,d")]
    public void Peu_de_differences_sont_appliquees_sur_place(string shown, string wanted)
    {
        var items = List(shown);

        Assert.True(items.TryUpdateInPlace(wanted.Split(','), maxAdjustments: 2));

        Assert.Equal(wanted, string.Join(',', items));
    }

    [Theory]
    [InlineData("a,b,c,d", "x,y,z")]
    [InlineData("a,b,c,d", "d,c,b,a")]
    public void Trop_de_differences_demandent_de_remplacer_la_liste(string shown, string wanted) =>
        Assert.False(List(shown).TryUpdateInPlace(wanted.Split(','), maxAdjustments: 2));
}
