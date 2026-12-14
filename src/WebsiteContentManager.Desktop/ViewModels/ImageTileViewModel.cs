using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WebsiteContentManager.Application.Editing;
using WebsiteContentManager.Desktop.Services;

namespace WebsiteContentManager.Desktop.ViewModels;

/// <summary>Actions possibles sur une vignette, traitées par l'éditeur qui l'affiche.</summary>
public interface IImageTileHost
{
    void SetCover(ImageTileViewModel tile);
    void Remove(ImageTileViewModel tile);
    void Move(ImageTileViewModel tile, int offset);
    void AddToGallery(ImageTileViewModel tile);
}

/// <summary>Vignette d'image (galerie du projet ou photo du NAS).</summary>
public sealed partial class ImageTileViewModel(DraftImage image, string caption, IImageTileHost host) : ObservableObject
{
    public DraftImage Image { get; } = image;
    public string Caption { get; } = caption;
    public bool IsOnline => Image is DraftImage.Online;
    public string OriginLabel => IsOnline ? "En ligne" : "À envoyer";

    [ObservableProperty]
    private Bitmap? preview;

    [ObservableProperty]
    private bool isLoading = true;

    [ObservableProperty]
    private bool isCover;

    /// <summary>Photo du NAS déjà ajoutée à la galerie.</summary>
    [ObservableProperty]
    private bool isInGallery;

    public async Task LoadPreviewAsync(ImagePreviewLoader loader)
    {
        Preview = await loader.LoadAsync(Image);
        IsLoading = false;
    }

    [RelayCommand]
    private void SetCover() => host.SetCover(this);

    [RelayCommand]
    private void Remove() => host.Remove(this);

    [RelayCommand]
    private void MoveLeft() => host.Move(this, -1);

    [RelayCommand]
    private void MoveRight() => host.Move(this, +1);

    [RelayCommand]
    private void AddToGallery() => host.AddToGallery(this);
}
