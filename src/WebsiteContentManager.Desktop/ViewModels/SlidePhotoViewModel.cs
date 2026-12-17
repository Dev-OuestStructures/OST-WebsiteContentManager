using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WebsiteContentManager.Application.Editing;
using WebsiteContentManager.Desktop.Services;

namespace WebsiteContentManager.Desktop.ViewModels;

/// <summary>Photo proposée pour une diapositive.</summary>
/// <param name="use">Fait de cette photo celle de la diapositive.</param>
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
