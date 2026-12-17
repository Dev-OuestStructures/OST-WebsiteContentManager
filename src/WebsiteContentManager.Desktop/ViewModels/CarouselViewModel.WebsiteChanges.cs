using CommunityToolkit.Mvvm.Input;
using WebsiteContentManager.Application.Editing;
using WebsiteContentManager.Application.Home;
using WebsiteContentManager.Domain.Catalog;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Desktop.ViewModels;

/// <summary>
/// Lecture du diaporama sur le site, et changements faits ailleurs pendant
/// la préparation : rien n'est remplacé sans l'accord de l'utilisateur.
/// </summary>
public sealed partial class CarouselViewModel
{
    /// <summary>Lit le diaporama ; un échec est affiché dans la rubrique, sans gêner le reste.</summary>
    [RelayCommand]
    private async Task LoadAsync()
    {
        try
        {
            await RefreshAsync(version: null, CancellationToken.None);
        }
        catch (Exception exception)
        {
            UnavailableReason = exception.Message;
        }
    }

    /// <summary>Relit le diaporama, sauf si <paramref name="version"/> est celle déjà lue.</summary>
    public async Task RefreshAsync(string? version, CancellationToken cancellationToken)
    {
        await access.WaitAsync(cancellationToken);
        try
        {
            if (site is null || version != site.Version)
            {
                Apply(await website.GetCarouselAsync(cancellationToken));
            }
        }
        finally
        {
            access.Release();
        }
    }

    /// <summary>Projets du site : la liste indique à quelle affaire mène chaque diapositive.</summary>
    public void SetProjects(IEnumerable<CatalogEntry> entries)
    {
        projects = new Dictionary<string, CatalogEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries)
        {
            if (entry.Project is { } project)
            {
                projects.TryAdd(PathKey(project.Path), entry);
            }
        }

        foreach (var slide in Slides)
        {
            LinkToProject(slide);
        }
    }

    private void Apply(HomeCarousel fresh)
    {
        UnavailableReason = null;
        if (site?.Version == fresh.Version)
        {
            return;
        }

        SuccessMessage = null;
        var isFirstRead = site is null;
        site = fresh;
        knownImages.UnionWith(fresh.Slides.Select(slide => slide.Image));
        var online = CarouselDraft.From(fresh);
        if (isFirstRead || !IsModified || BuildDraft().ChangesFrom(online).Count == 0)
        {
            Show(online);
        }
        else
        {
            Errors = [];
            HasConflict = true;
            UpdateChanges();
        }

        NotifyAvailability();
    }

    /// <summary>Affiche ce diaporama, sans modification en cours ; les diapositives déjà affichées sont gardées.</summary>
    private void Show(CarouselDraft draft)
    {
        isLoadingDraft = true;
        var selected = SelectedSlide;
        var selectedIndex = selected is null ? 0 : Slides.IndexOf(selected);
        var known = Slides.ToList();
        var shown = new List<SlideViewModel>();
        foreach (var slide in draft.Slides)
        {
            var existing = known.FirstOrDefault(candidate => candidate.Path == slide.Path);
            if (existing is null)
            {
                shown.Add(CreateSlide(slide, isOnWebsite: true));
                continue;
            }

            known.Remove(existing);
            existing.Load(slide);
            shown.Add(existing);
        }

        IsVisible = draft.IsVisible;
        if (!shown.SequenceEqual(Slides))
        {
            Slides.Clear();
            shown.ForEach(Slides.Add);
        }

        SelectedSlide = selected is not null && Slides.Contains(selected)
            ? selected
            : Slides.ElementAtOrDefault(Math.Clamp(selectedIndex, 0, Math.Max(0, Slides.Count - 1)));
        isLoadingDraft = false;
        HasConflict = false;
        Errors = [];
        UpdateChanges();
    }

    private bool CanKeepMine() => HasConflict;

    /// <summary>Garde la préparation : le prochain enregistrement remplacera la version du site.</summary>
    [RelayCommand(CanExecute = nameof(CanKeepMine))]
    private void KeepMine()
    {
        var online = site!.Slides.ToLookup(slide => slide.Path, slide => slide.Image);
        var usable = site.Slides.Select(slide => slide.Image).ToHashSet();
        foreach (var slide in Slides.ToList())
        {
            // Photo vue sur le site puis retirée depuis : son fichier a pu y être supprimé.
            var isGone = slide.Image is DraftImage.Online { Image: var image } && knownImages.Contains(image) && !usable.Contains(image);
            if (!slide.Rebase(online[slide.Path].FirstOrDefault(), isGone))
            {
                Slides.Remove(slide);
            }
        }

        HasConflict = false;
        OnContentChanged();
    }
}
