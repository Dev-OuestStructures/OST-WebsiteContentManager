using WebsiteContentManager.Desktop.Services;

namespace WebsiteContentManager.Desktop.Tests;

public sealed class AppearanceTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), $"ost-affichage-{Guid.NewGuid():N}");

    private string SettingsFile => Path.Combine(folder, "affichage.json");

    [Fact]
    public void Clair_par_defaut_et_choix_retrouve_a_la_prochaine_ouverture()
    {
        var appearance = new Appearance(SettingsFile);
        Assert.False(appearance.IsDark);

        appearance.IsDark = true;
        Assert.True(new Appearance(SettingsFile).IsDark);

        appearance.IsDark = false;
        Assert.False(new Appearance(SettingsFile).IsDark);
    }

    [Fact]
    public void Un_reglage_illisible_n_empeche_pas_l_ouverture()
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(SettingsFile, "{ abîmé");

        Assert.False(new Appearance(SettingsFile).IsDark);
    }

    public void Dispose()
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
