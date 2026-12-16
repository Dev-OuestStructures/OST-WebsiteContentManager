using System.Collections.ObjectModel;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WebsiteContentManager.Application.Editing;
using WebsiteContentManager.Application.Home;
using WebsiteContentManager.Desktop.Services;
using WebsiteContentManager.Domain.Catalog;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Desktop.ViewModels;

/// <summary>Diapositive de l'accueil : titre, photo, et projet vers lequel elle mène.</summary>
public sealed partial class SlideViewModel : ObservableObject
{
    private const string ProjectPages = "/projet/";

    private readonly ImagePreviewLoader previews;
    private readonly Action onChanged;
    /// <summary>Photo de cette diapositive sur le site ; null : diapositive ajoutée.</summary>
    private DraftImage? websiteImage;
    /// <summary>Photos prises sur l'ordinateur, gardées au choix.</summary>
    private readonly List<DraftImage> localImages = [];
    private bool isOpen;
    private bool isProjectKnown;

    /// <param name="isOnWebsite">Faux : diapositive ajoutée, pas encore enregistrée.</param>
    public SlideViewModel(SlideDraft draft, bool isOnWebsite, ImagePreviewLoader previews, Action onChanged)
    {
        this.previews = previews;
        this.onChanged = onChanged;
        Path = draft.Path;
        title = draft.Title;
        image = draft.Image;
        websiteImage = isOnWebsite ? draft.Image : null;
        _ = LoadPreviewAsync();
    }

    /// <summary>Page ouverte au clic, relative au site.</summary>
    public string Path { get; }

    [ObservableProperty]
    private string title;

    [ObservableProperty]
    private DraftImage image;

    /// <summary>Place dans le diaporama (1 = première affichée).</summary>
    [ObservableProperty]
    private int rank;

    /// <summary>Petite photo de la liste.</summary>
    [ObservableProperty]
    private Bitmap? preview;

    /// <summary>Grande photo de l'aperçu, chargée quand la diapositive est choisie.</summary>
    [ObservableProperty]
    private Bitmap? largePhoto;

    /// <summary>Projet vers lequel mène la diapositive ; null : autre page, ou projet supprimé.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Subtitle), nameof(Warning), nameof(HasWarning), nameof(PageLink))]
    private CatalogEntry? entry;

    /// <summary>Photos au choix : celle du site, celles de la fiche du projet, celles de l'ordinateur.</summary>
    public ObservableCollection<SlidePhotoViewModel> Photos { get; } = [];

    public PageLink? PageLink => PageLink.For(Entry?.Project);

    public string Subtitle => Entry is null
        ? $"Lien : {Path}"
        : string.Join("  ·  ", new[] { Entry.Affaire?.Code.Value ?? "Sans affaire", Entry.Affaire?.CityWithoutDistrict, $"{Entry.Year}" }
            .Where(part => !string.IsNullOrEmpty(part)));

    /// <summary>Lien qui ne mène plus à une page visible.</summary>
    public string? Warning => Entry switch
    {
        { Status: WebStatus.Hidden } => "Ce projet est masqué : les visiteurs qui cliquent arrivent sur une page introuvable.",
        null when isProjectKnown && Path.StartsWith(ProjectPages, StringComparison.OrdinalIgnoreCase) =>
            "Ce projet n'est plus sur le site : les visiteurs qui cliquent arrivent sur une page introuvable.",
        _ => null,
    };

    public bool HasWarning => Warning is not null;

    public SlideDraft ToDraft() => new(Title, Path, Image);

    /// <summary>Contenu relu sur le site, ou qui vient d'y être enregistré.</summary>
    public void Load(SlideDraft draft)
    {
        Title = draft.Title;
        Image = draft.Image;
        websiteImage = draft.Image;
        localImages.Clear();
        RefreshPhotos();
    }

    /// <summary>Les projets du site sont connus : <paramref name="project"/> est celui de cette diapositive.</summary>
    public void SetProject(CatalogEntry? project)
    {
        isProjectKnown = true;
        Entry = project;
        OnPropertyChanged(nameof(Warning));
        OnPropertyChanged(nameof(HasWarning));
        RefreshPhotos();
    }

    /// <summary>
    /// La photo du site n'est plus la même. Si la diapositive l'utilisait, elle
    /// prend la nouvelle, à défaut celle de la fiche du projet.
    /// </summary>
    /// <param name="isGone">La photo actuelle de la diapositive a été retirée du site.</param>
    /// <returns>Faux : plus aucune photo possible.</returns>
    public bool Rebase(ImageRef? onWebsite, bool isGone)
    {
        websiteImage = onWebsite is null ? null : new DraftImage.Online(onWebsite);
        if (isGone)
        {
            var replacement = onWebsite ?? Entry?.Project?.Content.LargestPhoto;
            if (replacement is null)
            {
                return false;
            }

            Image = new DraftImage.Online(replacement);
        }

        RefreshPhotos();
        return true;
    }

    /// <summary>La diapositive est choisie : grande photo et photos au choix.</summary>
    public void Open()
    {
        if (!isOpen)
        {
            isOpen = true;
            RefreshPhotos();
            _ = LoadLargePhotoAsync();
        }
    }

    /// <summary>Photo choisie sur l'ordinateur ou le NAS.</summary>
    public void UseLocalPhoto(string path)
    {
        var photo = new DraftImage.Local(path);
        if (!localImages.Contains(photo))
        {
            localImages.Add(photo);
        }

        Image = photo;
        RefreshPhotos();
    }

    partial void OnTitleChanged(string value) => onChanged();

    partial void OnImageChanged(DraftImage value)
    {
        foreach (var photo in Photos)
        {
            photo.IsUsed = photo.Image == value;
        }

        _ = LoadPreviewAsync();
        if (isOpen)
        {
            _ = LoadLargePhotoAsync();
        }

        onChanged();
    }

    private void RefreshPhotos()
    {
        if (!isOpen)
        {
            return;
        }

        var content = Entry?.Project?.Content;
        var images = new[] { websiteImage }.OfType<DraftImage>()
            .Concat(localImages)
            .Concat(content is null ? [] : content.Gallery.Prepend(content.LargestPhoto).Select(photo => new DraftImage.Online(photo)))
            .Distinct()
            .ToList();
        if (images.SequenceEqual(Photos.Select(photo => photo.Image)))
        {
            return;
        }

        Photos.Clear();
        foreach (var choice in images)
        {
            var photo = new SlidePhotoViewModel(choice, () => Image = choice) { IsUsed = choice == Image };
            Photos.Add(photo);
            _ = photo.LoadPreviewAsync(previews);
        }
    }

    private async Task LoadPreviewAsync()
    {
        var requested = Image;
        var loaded = await previews.LoadAsync(requested);
        if (requested == Image)
        {
            Preview = loaded;
        }
    }

    private async Task LoadLargePhotoAsync()
    {
        var requested = Image;
        // En attendant la grande photo, la petite donne déjà une idée.
        LargePhoto = await previews.LoadAsync(requested);
        var loaded = await previews.LoadLargeAsync(requested);
        if (requested == Image)
        {
            LargePhoto = loaded;
        }
    }
}

/// <summary>Photo proposée pour une diapositive.</summary>
public sealed partial class SlidePhotoViewModel(DraftImage image, Action use) : ObservableObject
{
    public DraftImage Image { get; } = image;

    [ObservableProperty]
    private Bitmap? preview;

    [ObservableProperty]
    private bool isLoading = true;

    /// <summary>Photo actuelle de la diapositive.</summary>
    [ObservableProperty]
    private bool isUsed;

    public async Task LoadPreviewAsync(ImagePreviewLoader loader)
    {
        Preview = await loader.LoadAsync(Image);
        IsLoading = false;
    }

    [RelayCommand]
    private void Use() => use();
}
