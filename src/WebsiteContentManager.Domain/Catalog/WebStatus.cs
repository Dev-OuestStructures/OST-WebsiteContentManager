namespace WebsiteContentManager.Domain.Catalog;

/// <summary>Situation d'une ligne du catalogue vis-à-vis du site.</summary>
public enum WebStatus
{
    /// <summary>Affaire sans projet sur le site.</summary>
    Absent,
    /// <summary>Projet présent mais masqué.</summary>
    Hidden,
    /// <summary>Projet visible sur le site.</summary>
    Online,
}
