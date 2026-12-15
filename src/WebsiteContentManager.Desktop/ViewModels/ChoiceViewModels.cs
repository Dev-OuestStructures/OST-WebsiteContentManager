using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WebsiteContentManager.Application.Editing;
using WebsiteContentManager.Domain.Affaires;

namespace WebsiteContentManager.Desktop.ViewModels;

/// <summary>Case à cocher générique (catégorie, partenaire) signalant ses changements à l'éditeur.</summary>
public partial class ChoiceViewModel(string value, string label, string? detail, bool isSelected, Action onChanged)
    : ObservableObject
{
    public string Value { get; } = value;
    public string Label { get; } = label;
    /// <summary>Précision affichée en gris (activité, « saisi à la main »…).</summary>
    public string? Detail { get; } = detail;

    [ObservableProperty]
    private bool isSelected = isSelected;

    partial void OnIsSelectedChanged(bool value) => onChanged();
}

/// <summary>Partenaire proposé : société de l'affaire, ou nom saisi à la main.</summary>
public sealed class PartnerItemViewModel(string name, bool fromDatabase, bool isSelected, Action onChanged)
    : ChoiceViewModel(name, name, fromDatabase ? null : "saisi à la main", isSelected, onChanged)
{
    public bool FromDatabase { get; } = fromDatabase;
}

/// <summary>Partenaires d'un rôle (architectes, maîtres d'ouvrage, entreprises).</summary>
public sealed partial class PartnerGroupViewModel(PartnerRole role, IEnumerable<PartnerItemViewModel> items, Action onChanged)
    : ObservableObject
{
    public PartnerRole Role { get; } = role;
    public string Title { get; } = role.Label();
    public ObservableCollection<PartnerItemViewModel> Items { get; } = new(items);
    public static int MaxNameLength => ProjectLimits.Name;

    /// <summary>Nom à ajouter : société absente de l'affaire, ou projet sans affaire.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddNameCommand))]
    private string newName = string.Empty;

    private bool CanAddName() => !string.IsNullOrWhiteSpace(NewName);

    /// <summary>Ajoute le nom, ou coche la société si elle est déjà proposée.</summary>
    [RelayCommand(CanExecute = nameof(CanAddName))]
    private void AddName()
    {
        var name = NewName.Trim();
        NewName = string.Empty;
        if (Items.FirstOrDefault(item => string.Equals(item.Value, name, StringComparison.OrdinalIgnoreCase)) is { } known)
        {
            known.IsSelected = true;
            return;
        }

        Items.Add(new PartnerItemViewModel(name, fromDatabase: false, isSelected: true, onChanged));
        onChanged();
    }
}
