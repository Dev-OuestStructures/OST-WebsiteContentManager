using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using WebsiteContentManager.Desktop.ViewModels;

namespace WebsiteContentManager.Desktop.Views;

public sealed partial class ProjectEditorView : UserControl
{
    public ProjectEditorView()
    {
        InitializeComponent();
        DropZone.AddHandler(DragDrop.DragOverEvent, OnDragOver);
        DropZone.AddHandler(DragDrop.DropEvent, OnDrop);
    }

    private static void OnDragOver(object? sender, DragEventArgs e) =>
        e.DragEffects = e.Data.Contains(DataFormats.Files) ? DragDropEffects.Copy : DragDropEffects.None;

    /// <summary>Photos glissées depuis l'Explorateur Windows.</summary>
    private void OnDrop(object? sender, DragEventArgs e)
    {
        var paths = e.Data.GetFiles()?.Select(item => item.TryGetLocalPath()).OfType<string>().ToList() ?? [];
        if (DataContext is ProjectEditorViewModel editor && paths.Count > 0)
        {
            editor.AddLocalImages(paths);
        }
    }
}
