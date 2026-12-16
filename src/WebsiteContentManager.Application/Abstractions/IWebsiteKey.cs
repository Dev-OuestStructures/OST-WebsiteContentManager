namespace WebsiteContentManager.Application.Abstractions;

/// <summary>D'où vient la clé API utilisée.</summary>
public enum WebsiteKeyOrigin
{
    /// <summary>Aucune clé : le site ne peut être ni lu ni modifié.</summary>
    None,
    /// <summary>Fournie avec l'application (configuration).</summary>
    Configuration,
    /// <summary>Saisie dans l'application, propre à l'utilisateur de ce poste.</summary>
    User,
}

/// <summary>Clé d'accès à l'API du site. Elle n'est jamais renvoyée en entier.</summary>
public interface IWebsiteKey
{
    WebsiteKeyOrigin Origin { get; }

    /// <summary>Derniers caractères de la clé utilisée, pour la reconnaître ; null : aucune clé, ou trop courte.</summary>
    string? Ending { get; }

    /// <summary>Une clé saisie remplace celle de la configuration, qui peut être rétablie.</summary>
    bool CanRestore { get; }

    /// <summary>Vérifie la clé auprès du site, puis la garde. En cas d'échec, l'ancienne reste utilisée.</summary>
    Task ChangeAsync(string key, CancellationToken cancellationToken);

    /// <summary>Oublie la clé saisie et revient à celle de la configuration.</summary>
    void Restore();
}
