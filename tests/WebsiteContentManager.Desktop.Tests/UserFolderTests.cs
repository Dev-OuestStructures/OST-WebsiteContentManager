using WebsiteContentManager.Desktop.Services;

namespace WebsiteContentManager.Desktop.Tests;

/// <summary>Réglages du poste : ceux des anciens emplacements sont gardés.</summary>
public sealed class UserFolderTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("jasp-").FullName;

    private string Current => Path.Combine(root, "OuestStructures", "JASP");

    public void Dispose() => Directory.Delete(root, recursive: true);

    [Theory]
    [InlineData("JASP")]
    [InlineData("WebsiteContentManager")]
    public void Les_reglages_d_un_ancien_emplacement_sont_repris(string formerName)
    {
        Write("ancien", "Ouest Structures", formerName);

        Assert.Equal(Current, UserFolder.Open(root));
        Assert.Equal("ancien", File.ReadAllText(Path.Combine(Current, "cle-api.dat")));
        Assert.False(Directory.Exists(Path.Combine(root, "Ouest Structures")));
    }

    [Fact]
    public void Les_reglages_actuels_ne_sont_jamais_remplaces()
    {
        Write("ancien", "Ouest Structures", "JASP");
        Write("actuel", "OuestStructures", "JASP");

        Assert.Equal("actuel", File.ReadAllText(Path.Combine(UserFolder.Open(root), "cle-api.dat")));
    }

    [Fact]
    public void Les_fichiers_d_un_autre_logiciel_ne_sont_pas_touches()
    {
        Write("ancien", "Ouest Structures", "JASP");
        Write("autre", "Ouest Structures", "Autre logiciel");

        UserFolder.Open(root);

        Assert.True(File.Exists(Path.Combine(root, "Ouest Structures", "Autre logiciel", "cle-api.dat")));
    }

    [Fact]
    public void Un_nouveau_poste_utilise_l_emplacement_actuel() => Assert.Equal(Current, UserFolder.Open(root));

    private void Write(string text, params string[] folder)
    {
        var path = Directory.CreateDirectory(Path.Combine([root, .. folder])).FullName;
        File.WriteAllText(Path.Combine(path, "cle-api.dat"), text);
    }
}
