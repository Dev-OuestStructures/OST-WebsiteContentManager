using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using WebsiteContentManager.Application.Home;
using WebsiteContentManager.Desktop.ViewModels;

namespace WebsiteContentManager.Desktop.Views;

public sealed partial class CarouselView : UserControl
{
    public const int MaxTitle = CarouselDraft.MaxTitle;

    /// <summary>Proportions de l'aperçu, proches de celles du diaporama sur un écran d'ordinateur.</summary>
    private const double PreviewRatio = 0.36;
    private const double MaxPreviewHeight = 340;

    public CarouselView()
    {
        InitializeComponent();
        Preview.SizeChanged += (_, e) => Preview.Height = Math.Min(MaxPreviewHeight, e.NewSize.Width * PreviewRatio);
        AddHandler(DragDrop.DragOverEvent, (_, e) =>
            e.DragEffects = e.Data.Contains(DataFormats.Files) ? DragDropEffects.Copy : DragDropEffects.None);
        AddHandler(DragDrop.DropEvent, OnDrop);
    }

    /// <summary>Photo glissée depuis l'Explorateur Windows.</summary>
    private void OnDrop(object? sender, DragEventArgs e)
    {
        var paths = e.Data.GetFiles()?.Select(item => item.TryGetLocalPath()).OfType<string>().ToList() ?? [];
        (DataContext as CarouselViewModel)?.DropPhotos(paths);
    }
}
