using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using WebsiteContentManager.Domain.Affaires;

namespace WebsiteContentManager.Desktop.ViewModels;

/// <summary>Case à cocher générique (catégorie, partenaire) signalant ses changements à l'éditeur.</summary>
public partial class ChoiceViewModel(string value, string label, string? detail, bool isSelected, Action onChanged)
    : ObservableObject
{
    public string Value { get; } = value;
    public string Label { get; } = label;
    /// <summary>Précision affichée en gris (activité, « saisi sur le site »…).</summary>
    public string? Detail { get; } = detail;

    [ObservableProperty]
    private bool isSelected = isSelected;

    partial void OnIsSelectedChanged(bool value) => onChanged();
}

/// <summary>Partenaire proposé : société de l'affaire, ou nom saisi directement sur le site.</summary>
public sealed class PartnerItemViewModel(string name, bool fromDatabase, bool isSelected, Action onChanged)
    : ChoiceViewModel(name, name, fromDatabase ? null : "saisi sur le site", isSelected, onChanged)
{
    public bool FromDatabase { get; } = fromDatabase;
}

/// <summary>Partenaires d'un rôle (architectes, maîtres d'ouvrage, entreprises).</summary>
public sealed class PartnerGroupViewModel(PartnerRole role, IEnumerable<PartnerItemViewModel> items)
{
    public PartnerRole Role { get; } = role;
    public string Title { get; } = role.Label();
    public ObservableCollection<PartnerItemViewModel> Items { get; } = new(items);
    public bool IsEmpty => Items.Count == 0;
}
