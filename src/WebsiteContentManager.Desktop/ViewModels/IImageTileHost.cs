namespace WebsiteContentManager.Desktop.ViewModels;

/// <summary>Actions possibles sur une vignette, traitées par l'éditeur qui l'affiche.</summary>
public interface IImageTileHost
{
    /// <summary>Fait de la photo l'image principale (vignette et en-tête de la fiche).</summary>
    void SetCover(ImageTileViewModel tile);

    void Remove(ImageTileViewModel tile);

    /// <param name="offset">-1 : vers la gauche ; +1 : vers la droite.</param>
    void Move(ImageTileViewModel tile, int offset);

    /// <summary>Photo du NAS ajoutée à la galerie.</summary>
    void AddToGallery(ImageTileViewModel tile);
}
