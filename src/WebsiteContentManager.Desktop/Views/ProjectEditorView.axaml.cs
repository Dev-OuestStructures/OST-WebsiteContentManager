using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using WebsiteContentManager.Desktop.ViewModels;

namespace WebsiteContentManager.Desktop.Views;

public sealed partial class ProjectEditorView : UserControl
{
    private const int ImagesSection = 1;

    /// <summary>Part de la hauteur donnée à la photo en tête, entre deux limites.</summary>
    private const double HeroRatio = 0.24;
    private const double MinHeroHeight = 96;
    private const double MaxHeroHeight = 260;

    private ProjectEditorViewModel? editor;

    public ProjectEditorView()
    {
        InitializeComponent();
        SizeChanged += (_, _) => ArrangeHero();
        DataContextChanged += (_, _) => OnEditorChanged();
        // Les photos se déposent n'importe où sur la fiche.
        AddHandler(DragDrop.DragOverEvent, OnDragOver);
        AddHandler(DragDrop.DragLeaveEvent, (_, _) => HighlightDropZone(false));
        AddHandler(DragDrop.DropEvent, OnDrop);
    }

    /// <summary>La vue est réutilisée d'une fiche à l'autre : même onglet, mais en haut de page.</summary>
    private void OnEditorChanged()
    {
        if (editor is not null)
        {
            editor.PropertyChanged -= OnEditorPropertyChanged;
        }

        editor = DataContext as ProjectEditorViewModel;
        if (editor is not null)
        {
            editor.PropertyChanged += OnEditorPropertyChanged;
        }

        ArrangeHero();
        foreach (var scroller in Sections.GetVisualDescendants().OfType<ScrollViewer>().Where(scroller => scroller.Classes.Contains("section")))
        {
            scroller.ScrollToHome();
        }
    }

    private void OnEditorPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ProjectEditorViewModel.HasCover))
        {
            ArrangeHero();
        }
    }

    /// <summary>Grande photo si la fenêtre le permet ; simple bandeau quand il n'y en a pas.</summary>
    private void ArrangeHero() => Hero.Height = editor?.HasCover == true
        ? Math.Clamp(Bounds.Height * HeroRatio, MinHeroHeight, MaxHeroHeight)
        : MinHeroHeight;

    private void OnDragOver(object? sender, DragEventArgs e)
    {
        var hasFiles = e.Data.Contains(DataFormats.Files);
        e.DragEffects = hasFiles ? DragDropEffects.Copy : DragDropEffects.None;
        if (hasFiles)
        {
            Sections.SelectedIndex = ImagesSection;
        }

        HighlightDropZone(hasFiles);
    }

    /// <summary>Photos glissées depuis l'Explorateur Windows.</summary>
    private void OnDrop(object? sender, DragEventArgs e)
    {
        HighlightDropZone(false);
        var paths = e.Data.GetFiles()?.Select(item => item.TryGetLocalPath()).OfType<string>().ToList() ?? [];
        if (editor is not null && paths.Count > 0)
        {
            editor.AddLocalImages(paths);
        }
    }

    private void HighlightDropZone(bool isActive) => DropZone.Classes.Set("active", isActive);
}
