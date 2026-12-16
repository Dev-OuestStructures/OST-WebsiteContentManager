namespace WebsiteContentManager.Desktop.Tests;

/// <summary>Menu « Réglages » : changement de la clé API.</summary>
public sealed class SettingsTests : MainWindowTests
{
    [Fact]
    public async Task Une_nouvelle_cle_relit_le_site_et_rouvre_le_suivi()
    {
        using var closing = new CancellationTokenSource();
        await Load();
        var following = main.FollowWebsiteAsync(closing.Token);
        events.Announce("v1");
        await Until(() => main.IsLive);

        Online("v2", Project(1, "a", "Relu avec la nouvelle clé"));
        main.Settings.NewKey = "nouvelle";
        await main.Settings.SaveKeyCommand.ExecuteAsync(null);

        await Until(() => Row("a").Title == "Relu avec la nouvelle clé" && events.Connections == 2);
        Assert.Equal("nouvelle", websiteKey.Key);
        Assert.Equal(string.Empty, main.Settings.NewKey);
        Assert.NotNull(main.Settings.Confirmation);
        Assert.True(main.Settings.CanRestoreKey);
        await closing.CancelAsync();
        await following;
    }

    [Fact]
    public async Task Une_cle_refusee_reste_a_corriger_sans_relire_le_site()
    {
        await Load();
        websiteKey.Failure = "Le site refuse cette clé.";
        Assert.False(main.Settings.SaveKeyCommand.CanExecute(null));
        main.Settings.NewKey = "mauvaise";

        await main.Settings.SaveKeyCommand.ExecuteAsync(null);

        Assert.Equal(("Le site refuse cette clé.", "mauvaise"), (main.Settings.Error, main.Settings.NewKey));
        Assert.Equal(1, website.CatalogReads);

        main.Settings.Open();
        Assert.Equal((null, string.Empty), (main.Settings.Error, main.Settings.NewKey));
    }
}
