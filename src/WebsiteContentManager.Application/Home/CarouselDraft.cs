using WebsiteContentManager.Application.Editing;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Application.Home;

/// <summary>Diapositive en préparation. La photo peut être un fichier local ou une photo de la fiche du projet.</summary>
public sealed record SlideDraft(string Title, string Path, DraftImage Image);

/// <summary>Diaporama de l'accueil en préparation, avant enregistrement.</summary>
public sealed record CarouselDraft(bool IsVisible, IReadOnlyList<SlideDraft> Slides)
{
    /// <summary>Limite du site (site-settings-data.ts, SETTINGS_LIMITS.short).</summary>
    public const int MaxTitle = 200;

    public static CarouselDraft From(HomeCarousel carousel) => new(
        carousel.IsVisible,
        [.. carousel.Slides.Select(slide => new SlideDraft(slide.Title, slide.Path, new DraftImage.Online(slide.Image)))]);

    /// <summary>Ce qui diffère d'un autre diaporama, nommé pour l'utilisateur ; vide : rien à enregistrer.</summary>
    public IReadOnlyList<string> ChangesFrom(CarouselDraft other)
    {
        var changes = new List<string>();
        if (IsVisible != other.IsVisible)
        {
            changes.Add("Affichage");
        }

        if (Slides.SequenceEqual(other.Slides))
        {
            return changes;
        }

        var isSameSelection = Paths(this).Order(StringComparer.Ordinal).SequenceEqual(Paths(other).Order(StringComparer.Ordinal));
        (bool IsChanged, string Label)[] sections =
        [
            (!isSameSelection, "Projets à la une"),
            (isSameSelection && !Paths(this).SequenceEqual(Paths(other)), "Ordre"),
            (Differs(other, slide => slide.Title), "Titres"),
            (Differs(other, slide => slide.Image), "Photos"),
        ];
        var labels = sections.Where(section => section.IsChanged).Select(section => section.Label).ToList();
        // Deux diapositives vers la même page, échangées : aucune valeur ne change, seulement leur place.
        changes.AddRange(labels.Count > 0 ? labels : ["Ordre"]);
        return changes;
    }

    /// <summary>Contrôles avant enregistrement, avec des messages compréhensibles par tous.</summary>
    public IReadOnlyList<string> Validate(int maxSlides)
    {
        var errors = new List<string>();
        if (Slides.Count > maxSlides)
        {
            errors.Add($"{maxSlides} diapositives au maximum.");
        }

        foreach (var (index, slide) in Slides.Index())
        {
            if (string.IsNullOrWhiteSpace(slide.Title))
            {
                errors.Add($"Diapositive {index + 1} : le titre est obligatoire.");
            }
            else if (slide.Title.Trim().Length > MaxTitle)
            {
                errors.Add($"Diapositive {index + 1} : le titre dépasse {MaxTitle} caractères.");
            }
        }

        return errors;
    }

    private static IEnumerable<string> Paths(CarouselDraft draft) => draft.Slides.Select(slide => slide.Path);

    /// <summary>Une diapositive présente des deux côtés a une valeur différente.</summary>
    private bool Differs(CarouselDraft other, Func<SlideDraft, object> value)
    {
        var known = other.Slides.ToLookup(slide => slide.Path, value);
        return Slides.Any(slide => known.Contains(slide.Path) && !known[slide.Path].Contains(value(slide)));
    }
}
