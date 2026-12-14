using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Application.Editing;

/// <summary>Image d'un brouillon : déjà en ligne, ou fichier de l'ordinateur / du NAS à envoyer.</summary>
public abstract record DraftImage
{
    private DraftImage()
    {
    }

    /// <summary>Adresse affichable (URL en ligne ou chemin du fichier).</summary>
    public abstract string Source { get; }

    public sealed record Online(ImageRef Image) : DraftImage
    {
        public override string Source => Image.Url;
    }

    public sealed record Local(string Path) : DraftImage
    {
        public override string Source => Path;
    }
}
