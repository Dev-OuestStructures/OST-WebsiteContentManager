namespace WebsiteContentManager.Desktop.ViewModels;

/// <summary>Ce qui est arrivé sur le site à une fiche en cours de modification.</summary>
public enum WebsiteConflict
{
    None,
    /// <summary>Contenu modifié par quelqu'un d'autre.</summary>
    Modified,
    /// <summary>Projet supprimé du site.</summary>
    Removed,
}
