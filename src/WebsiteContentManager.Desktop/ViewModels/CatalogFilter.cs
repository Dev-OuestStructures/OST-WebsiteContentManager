using CommunityToolkit.Mvvm.ComponentModel;
using WebsiteContentManager.Domain.Catalog;

namespace WebsiteContentManager.Desktop.ViewModels;

/// <summary>Filtres de la liste.</summary>
public enum CatalogFilter
{
    All,
    Online,
    Hidden,
    NotOnWebsite,
    ToImprove,
    WithoutAffaire,
    Modified,
}

/// <summary>Choix de filtre : libellé et nombre de lignes concernées.</summary>
/// <param name="isQuick">Toujours proposé au-dessus de la liste ; les autres sont dans le menu « Filtrer et trier ».</param>
public sealed partial class FilterOption(CatalogFilter filter, string label, string tooltip, bool isQuick = false) : ObservableObject
{
    public CatalogFilter Filter { get; } = filter;
    public string Label { get; } = label;
    public string Tooltip { get; } = tooltip;

    [ObservableProperty]
    private int count;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsShown))]
    private bool isActive;

    /// <summary>Affiché au-dessus de la liste : les filtres courants, et celui en cours.</summary>
    public bool IsShown => isQuick || IsActive;

    public bool Matches(CatalogRowViewModel row) => Filter switch
    {
        CatalogFilter.Online => row.Status == WebStatus.Online,
        CatalogFilter.Hidden => row.Status == WebStatus.Hidden,
        CatalogFilter.NotOnWebsite => row.Status == WebStatus.Absent,
        CatalogFilter.ToImprove => row.Status == WebStatus.Online && row.Rating <= PresentabilityLevel.Moyenne,
        CatalogFilter.WithoutAffaire => row.IsWithoutAffaire,
        CatalogFilter.Modified => row.IsModified,
        _ => true,
    };

    public static IReadOnlyList<FilterOption> CreateAll() =>
    [
        new(CatalogFilter.All, "Tout", "Toutes les affaires et tous les projets du site", isQuick: true),
        new(CatalogFilter.Online, "En ligne", "Projets visibles sur le site", isQuick: true),
        new(CatalogFilter.ToImprove, "À améliorer", "En ligne avec une présentation moyenne ou moins", isQuick: true),
        new(CatalogFilter.Hidden, "Masqués", "Projets présents sur le site mais masqués"),
        new(CatalogFilter.NotOnWebsite, "Pas sur le site", "Affaires jamais publiées"),
        new(CatalogFilter.WithoutAffaire, "Sans affaire", "Projets du site pas encore reliés à une affaire"),
        new(CatalogFilter.Modified, "Modifiés", "Modifications pas encore publiées"),
    ];
}
