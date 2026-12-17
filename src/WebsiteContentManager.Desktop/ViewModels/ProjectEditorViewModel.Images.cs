using System.Collections.ObjectModel;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WebsiteContentManager.Application.Editing;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Desktop.ViewModels;

/// <summary>Images de la fiche : galerie, image principale et photos du dossier de l'affaire sur le NAS.</summary>
public sealed partial class ProjectEditorViewModel
{
    /// <summary>Fichier d'origine des photos envoyées depuis cette fiche, par référence sur le site.</summary>
    private readonly Dictionary<string, string> uploadedFrom = [];

    /// <summary>Image affichée (ou en cours de chargement) en tête de la fiche.</summary>
    private DraftImage? shownCover;

    public ObservableCollection<ImageTileViewModel> Gallery { get; } = [];

    /// <summary>Nouvelle image principale ; null : celle déjà en ligne est conservée.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNewCover), nameof(HasCover))]
    private ImageTileViewModel? coverTile;

    /// <summary>Image principale, en grand en tête de la fiche.</summary>
    [ObservableProperty]
    private Bitmap? coverPhoto;

    public bool HasNewCover => CoverTile is not null;
    public bool HasCover => HasNewCover || IsOnWebsite;

    public ObservableCollection<ImageTileViewModel> NasPhotos { get; } = [];

    [ObservableProperty]
    private bool isNasLoading;

    [ObservableProperty]
    private string? nasMessage;

    [RelayCommand]
    private async Task AddFilesAsync()
    {
        var folder = Entry.Affaire is { } affaire ? services.Photos.FindPhotoFolder(affaire) : null;
        AddLocalImages(await services.UserInteraction.PickImagesAsync(folder));
    }

    /// <summary>Photos choisies ou glissées depuis l'Explorateur ; celles déjà dans la galerie sont ignorées.</summary>
    public void AddLocalImages(IEnumerable<string> paths)
    {
        var known = GallerySources();
        foreach (var path in paths.Where(path => ImageFormats.IsImage(path) && known.Add(path)))
        {
            AddTileToGallery(CreateTile(new DraftImage.Local(path)));
        }

        RefreshNasMarks();
    }

    public void AddToGallery(ImageTileViewModel tile) => AddLocalImages([tile.Image.Source]);

    public void SetCover(ImageTileViewModel tile)
    {
        var galleryTile = Gallery.FirstOrDefault(candidate => SourceOf(candidate) == SourceOf(tile));
        if (galleryTile is null)
        {
            galleryTile = CreateTile(tile.Image);
            Gallery.Insert(0, galleryTile);
        }

        if (CoverTile is not null)
        {
            CoverTile.IsCover = false;
        }

        galleryTile.IsCover = true;
        CoverTile = galleryTile;
        RefreshNasMarks();
        OnContentChanged();
    }

    public void Remove(ImageTileViewModel tile)
    {
        Gallery.Remove(tile);
        if (CoverTile == tile)
        {
            CoverTile = null;
        }

        RefreshNasMarks();
        OnContentChanged();
    }

    public void Move(ImageTileViewModel tile, int offset)
    {
        if (Gallery.TryMove(tile, Gallery.IndexOf(tile) + offset))
        {
            OnContentChanged();
        }
    }

    bool IReorderHost.CanDrag(object item) => !IsPublishing;

    bool IReorderHost.CanDrop(object item, object target) => true;

    void IReorderHost.Reorder(object item, object target, bool after)
    {
        if (item is ImageTileViewModel tile && target is ImageTileViewModel targetTile && Gallery.TryMoveNextTo(tile, targetTile, after))
        {
            OnContentChanged();
        }
    }

    [RelayCommand]
    private async Task LoadNasPhotosAsync()
    {
        if (Entry.Affaire is not { } affaire || IsNasLoading)
        {
            return;
        }

        IsNasLoading = true;
        NasMessage = null;
        NasPhotos.Clear();
        try
        {
            var photos = await services.Photos.FindPhotosAsync(affaire, CancellationToken.None);
            foreach (var photo in photos)
            {
                var caption = string.IsNullOrEmpty(photo.Folder) ? Path.GetFileName(photo.Path) : $"{photo.Folder} · {Path.GetFileName(photo.Path)}";
                NasPhotos.Add(CreateTile(new DraftImage.Local(photo.Path), caption));
            }

            NasMessage = photos.Count == 0
                ? "Aucune photo trouvée dans le dossier de l'affaire sur le NAS."
                : $"{photos.Count} photo(s) dans le dossier de l'affaire. Cliquez sur « Ajouter » pour les mettre dans la galerie.";
            RefreshNasMarks();
        }
        catch (Exception exception)
        {
            NasMessage = $"NAS inaccessible : {exception.Message}";
        }
        finally
        {
            IsNasLoading = false;
        }
    }

    [RelayCommand]
    private void OpenNasFolder()
    {
        if (Entry.Affaire is { } affaire && services.Photos.FindPhotoFolder(affaire) is { } folder)
        {
            services.UserInteraction.OpenFolder(folder);
        }
    }

    /// <summary>Galerie du brouillon chargé, sans nouvelle image principale.</summary>
    private void LoadGallery(IEnumerable<DraftImage> images)
    {
        Gallery.Clear();
        foreach (var image in images)
        {
            Gallery.Add(CreateTile(image));
        }

        CoverTile = null;
        RefreshNasMarks();
    }

    private void AddTileToGallery(ImageTileViewModel tile)
    {
        Gallery.Add(tile);
        // Première image d'un nouveau projet : elle devient l'image principale.
        if (CoverTile is null && !IsOnWebsite)
        {
            SetCover(tile);
        }

        OnContentChanged();
    }

    /// <summary>La galerie enregistrée garde l'ordre du brouillon.</summary>
    private void RememberUploads(IReadOnlyList<DraftImage> sent, IReadOnlyList<ImageRef> saved)
    {
        foreach (var (image, reference) in sent.Zip(saved))
        {
            if (image is DraftImage.Local local)
            {
                uploadedFrom[reference.Ref] = local.Path;
            }
        }
    }

    /// <summary>Coche les photos du NAS déjà présentes dans la galerie.</summary>
    private void RefreshNasMarks()
    {
        var inGallery = GallerySources();
        foreach (var photo in NasPhotos)
        {
            photo.IsInGallery = inGallery.Contains(photo.Image.Source);
        }
    }

    private HashSet<string> GallerySources() => Gallery.Select(SourceOf).ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>Une photo envoyée depuis cette fiche reste reconnue par son fichier d'origine.</summary>
    private string SourceOf(ImageTileViewModel tile) =>
        tile.Image is DraftImage.Online online && uploadedFrom.TryGetValue(online.Image.Ref, out var path) ? path : tile.Image.Source;

    private ImageTileViewModel CreateTile(DraftImage image, string? caption = null)
    {
        var tile = new ImageTileViewModel(image, caption ?? Path.GetFileName(image.Source), this);
        _ = tile.LoadPreviewAsync(services.Previews);
        return tile;
    }

    private async Task LoadCoverPhotoAsync()
    {
        var current = Entry.Project is { Content: var content } ? new DraftImage.Online(content.Hero ?? content.Thumbnail) : null;
        var cover = CoverTile?.Image ?? current;
        if (cover == shownCover)
        {
            return;
        }

        shownCover = cover;
        CoverPhoto = CoverTile?.Preview;
        var photo = cover is null ? null : await services.Previews.LoadLargeAsync(cover);
        // Une autre image a pu être choisie pendant le chargement.
        if (cover == shownCover)
        {
            CoverPhoto = photo;
        }
    }

    partial void OnCoverTileChanged(ImageTileViewModel? value)
    {
        if (!isLoadingDraft)
        {
            _ = LoadCoverPhotoAsync();
        }
    }
}
