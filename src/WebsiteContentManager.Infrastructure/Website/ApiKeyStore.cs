using System.Security.Cryptography;
using System.Text;

namespace WebsiteContentManager.Infrastructure.Website;

/// <summary>
/// Clé API saisie dans l'application : prioritaire sur la configuration, gardée
/// dans le profil de l'utilisateur et chiffrée par Windows (DPAPI), donc
/// illisible depuis un autre compte ou un autre poste.
/// </summary>
internal sealed class ApiKeyStore
{
    private readonly WebsiteOptions options;
    private readonly string file;
    private readonly string configured;

    /// <param name="options">Reçoit la clé à utiliser, relue à chaque appel du site.</param>
    /// <param name="file">Fichier de la clé saisie.</param>
    public ApiKeyStore(WebsiteOptions options, string file)
    {
        this.options = options;
        this.file = file;
        configured = options.ApiToken;
        if (Read() is { Length: > 0 } saved)
        {
            options.ApiToken = saved;
            IsCustom = true;
        }
    }

    public string Current => options.ApiToken;

    /// <summary>La clé utilisée a été saisie dans l'application.</summary>
    public bool IsCustom { get; private set; }

    public bool HasConfigured => !string.IsNullOrWhiteSpace(configured);

    public void Save(string key)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllBytes(file, Protect(Encoding.UTF8.GetBytes(key)));
        options.ApiToken = key;
        IsCustom = true;
    }

    public void Restore()
    {
        File.Delete(file);
        options.ApiToken = configured;
        IsCustom = false;
    }

    /// <summary>Null : rien d'enregistré, ou fichier illisible (profil copié d'un autre poste).</summary>
    private string? Read()
    {
        try
        {
            return File.Exists(file) ? Encoding.UTF8.GetString(Unprotect(File.ReadAllBytes(file))) : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or CryptographicException)
        {
            return null;
        }
    }

    private static byte[] Protect(byte[] data) => OperatingSystem.IsWindows()
        ? ProtectedData.Protect(data, null, DataProtectionScope.CurrentUser)
        : throw new PlatformNotSupportedException("La clé ne peut être enregistrée que sous Windows.");

    private static byte[] Unprotect(byte[] data) => OperatingSystem.IsWindows()
        ? ProtectedData.Unprotect(data, null, DataProtectionScope.CurrentUser)
        : throw new CryptographicException("Clé enregistrée sous Windows.");
}
