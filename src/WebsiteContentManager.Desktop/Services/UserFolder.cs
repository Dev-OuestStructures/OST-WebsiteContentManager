namespace WebsiteContentManager.Desktop.Services;

/// <summary>Dossier des réglages propres à l'utilisateur et au poste.</summary>
internal static class UserFolder
{
    /// <summary>Dossier commun aux logiciels de l'entreprise (Géode…).</summary>
    private const string Company = "OuestStructures";

    private const string FormerCompany = "Ouest Structures";

    /// <summary>Noms successifs du dossier de l'application, du plus récent au plus ancien.</summary>
    private static readonly string[] FormerNames = [AppIdentity.Name, "WebsiteContentManager"];

    public static string Path { get; } = Open(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));

    /// <summary>Dossier des réglages ; ceux enregistrés à un ancien emplacement y sont repris.</summary>
    /// <param name="root">Dossier des données locales de l'utilisateur.</param>
    internal static string Open(string root)
    {
        var folder = System.IO.Path.Combine(root, Company, AppIdentity.Name);
        var former = FormerNames
            .Select(name => System.IO.Path.Combine(root, FormerCompany, name))
            .FirstOrDefault(Directory.Exists);
        if (former is null || Directory.Exists(folder))
        {
            return folder;
        }

        try
        {
            Directory.CreateDirectory(System.IO.Path.Combine(root, Company));
            Directory.Move(former, folder);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Dossier utilisé par l'ancienne version encore ouverte : il sera repris au prochain démarrage.
            return former;
        }

        DeleteIfEmpty(System.IO.Path.Combine(root, FormerCompany));
        return folder;
    }

    private static void DeleteIfEmpty(string folder)
    {
        try
        {
            // Sans l'option récursive, un dossier qui contient encore quelque chose est refusé.
            Directory.Delete(folder);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Un dossier vide ne gêne pas.
        }
    }
}
