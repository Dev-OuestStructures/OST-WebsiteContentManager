using CommunityToolkit.Mvvm.Input;
using WebsiteContentManager.Application.Editing;
using WebsiteContentManager.Application.Home;
using WebsiteContentManager.Domain.Catalog;

namespace WebsiteContentManager.Desktop.ViewModels;

/// <summary>Préparation du diaporama : diapositives ajoutées, retirées, déplacées, et leurs photos.</summary>
public sealed partial class CarouselViewModel
{
    /// <summary>Met un projet à la une, en dernière position.</summary>
    public void Add(CatalogEntry entry)
    {
        if (!CanAdd || entry.Project is not { } project)
        {
            return;
        }

        var slide = CreateSlide(
            new SlideDraft(project.Content.Title, project.Path, new DraftImage.Online(project.Content.LargestPhoto)),
            isOnWebsite: false);
        Slides.Add(slide);
        SelectedSlide = slide;
        OnContentChanged();
    }

    private bool CanEditSlide(SlideViewModel? slide) => (slide ?? SelectedSlide) is not null && !IsSaving;

    /// <summary>Retire une diapositive (celle choisie par défaut) ; le projet reste sur le site.</summary>
    [RelayCommand(CanExecute = nameof(CanEditSlide))]
    private void Remove(SlideViewModel? slide)
    {
        slide ??= SelectedSlide;
        var index = slide is null ? -1 : Slides.IndexOf(slide);
        if (index < 0)
        {
            return;
        }

        var selected = SelectedSlide;
        Slides.RemoveAt(index);
        SelectedSlide = selected != slide ? selected : Slides.ElementAtOrDefault(Math.Min(index, Slides.Count - 1));
        OnContentChanged();
    }

    private bool CanMoveUp() => !IsSaving && SelectedSlide is { } slide && Slides.IndexOf(slide) > 0;

    private bool CanMoveDown() => !IsSaving && SelectedSlide is { } slide && Slides.IndexOf(slide) is var index and >= 0 && index < Slides.Count - 1;

    [RelayCommand(CanExecute = nameof(CanMoveUp))]
    private void MoveUp() => MoveSelectedBy(-1);

    [RelayCommand(CanExecute = nameof(CanMoveDown))]
    private void MoveDown() => MoveSelectedBy(+1);

    private void MoveSelectedBy(int offset)
    {
        var slide = SelectedSlide!;
        if (Slides.TryMove(slide, Slides.IndexOf(slide) + offset))
        {
            OnSlideMoved(slide);
        }
    }

    bool IReorderHost.CanDrag(object item) => !IsSaving;

    bool IReorderHost.CanDrop(object item, object target) => true;

    void IReorderHost.Reorder(object item, object target, bool after)
    {
        if (item is SlideViewModel slide && target is SlideViewModel targetSlide && Slides.TryMoveNextTo(slide, targetSlide, after))
        {
            OnSlideMoved(slide);
        }
    }

    private void OnSlideMoved(SlideViewModel slide)
    {
        SelectedSlide = slide;
        OnContentChanged();
    }

    private bool HasSelectedSlide() => SelectedSlide is not null;

    [RelayCommand(CanExecute = nameof(HasSelectedSlide))]
    private async Task BrowsePhotoAsync()
    {
        var slide = SelectedSlide!;
        var folder = slide.Entry?.Affaire is { } affaire ? photos.FindPhotoFolder(affaire) : null;
        UsePhoto(slide, await userInteraction.PickImagesAsync(folder));
    }

    /// <summary>Photo déposée depuis l'Explorateur : remplace celle de la diapositive choisie.</summary>
    public void DropPhotos(IEnumerable<string> paths)
    {
        if (SelectedSlide is { } slide && !IsSaving)
        {
            UsePhoto(slide, paths);
        }
    }

    private static void UsePhoto(SlideViewModel slide, IEnumerable<string> paths)
    {
        if (paths.FirstOrDefault(ImageFormats.IsImage) is { } path)
        {
            slide.UseLocalPhoto(path);
        }
    }

    [RelayCommand]
    private void OpenHomePage()
    {
        if (site is not null)
        {
            userInteraction.OpenUrl(site.PageUrl);
        }
    }

    [RelayCommand]
    private void OpenProjectPage()
    {
        if (SelectedSlide?.PageLink is { } link)
        {
            userInteraction.OpenUrl(link.Url);
        }
    }

    /// <summary>Projets en ligne qui ne sont pas déjà à la une, dans l'ordre du site.</summary>
    private IEnumerable<CatalogRowViewModel> Proposals(CatalogViewModel catalog)
    {
        var shown = Slides.Select(slide => PathKey(slide.Path)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return catalog.AllRows
            .Where(row => row.Status == WebStatus.Online && shown.Add(PathKey(row.Entry.Project!.Path)))
            .OrderBy(row => row.Position);
    }

    partial void OnIsVisibleChanged(bool value) => OnContentChanged();

    partial void OnSelectedSlideChanged(SlideViewModel? value) => value?.Open();
}
