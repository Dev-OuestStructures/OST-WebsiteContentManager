using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using WebsiteContentManager.Desktop.ViewModels;

namespace WebsiteContentManager.Desktop.Views;

public sealed partial class ProjectEditorView : UserControl
{
    /// <summary>Largeur à partir de laquelle les réglages passent dans une colonne à droite.</summary>
    private const double TwoColumnsWidth = 860;

    private bool? hasTwoColumns;

    public ProjectEditorView()
    {
        InitializeComponent();
        ArrangeColumns(twoColumns: false);
        SizeChanged += (_, e) => ArrangeColumns(e.NewSize.Width >= TwoColumnsWidth);
        // La vue est réutilisée d'une fiche à l'autre : chaque fiche s'ouvre en haut.
        DataContextChanged += (_, _) => Scroller.ScrollToHome();
        ImagesCard.AddHandler(DragDrop.DragOverEvent, OnDragOver);
        ImagesCard.AddHandler(DragDrop.DragLeaveEvent, (_, _) => HighlightDropZone(false));
        ImagesCard.AddHandler(DragDrop.DropEvent, OnDrop);
    }

    /// <summary>
    /// Deux colonnes : textes et images à gauche, réglages et classement à droite.
    /// Une colonne : réglages, textes et images, puis classement.
    /// </summary>
    private void ArrangeColumns(bool twoColumns)
    {
        if (hasTwoColumns == twoColumns)
        {
            return;
        }

        hasTwoColumns = twoColumns;
        Body.ColumnDefinitions = new ColumnDefinitions(twoColumns ? "*,340" : "*");
        Body.RowDefinitions = new RowDefinitions(twoColumns ? "Auto" : "Auto,Auto");
        Grid.SetColumn(SideColumn, twoColumns ? 1 : 0);
        Grid.SetRow(MainColumn, twoColumns ? 0 : 1);

        (Classification.Parent as Panel)?.Children.Remove(Classification);
        (twoColumns ? SideColumn : MainColumn).Children.Add(Classification);
    }

    private void OnDragOver(object? sender, DragEventArgs e)
    {
        var hasFiles = e.Data.Contains(DataFormats.Files);
        e.DragEffects = hasFiles ? DragDropEffects.Copy : DragDropEffects.None;
        HighlightDropZone(hasFiles);
    }

    /// <summary>Photos glissées depuis l'Explorateur Windows.</summary>
    private void OnDrop(object? sender, DragEventArgs e)
    {
        HighlightDropZone(false);
        var paths = e.Data.GetFiles()?.Select(item => item.TryGetLocalPath()).OfType<string>().ToList() ?? [];
        if (DataContext is ProjectEditorViewModel editor && paths.Count > 0)
        {
            editor.AddLocalImages(paths);
        }
    }

    private void HighlightDropZone(bool isActive) => DropZone.Classes.Set("active", isActive);
}
