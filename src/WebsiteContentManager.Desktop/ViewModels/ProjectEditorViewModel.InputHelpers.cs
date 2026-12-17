using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WebsiteContentManager.Application.Editing;
using WebsiteContentManager.Domain.Affaires;

namespace WebsiteContentManager.Desktop.ViewModels;

/// <summary>Aides à la saisie : valeurs tirées de l'affaire, localisation, liens vers le site et la carte.</summary>
public sealed partial class ProjectEditorViewModel
{
    /// <summary>Coordonnées collées depuis une carte : « 48.1173, -1.6778 ».</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasInvalidCoordinates))]
    [NotifyCanExecuteChangedFor(nameof(UseCoordinatesCommand))]
    private string coordinates = string.Empty;

    public bool HasInvalidCoordinates => !string.IsNullOrWhiteSpace(Coordinates) && !CanUseCoordinates();

    [RelayCommand]
    private void SuggestTitle()
    {
        if (Entry.Affaire is { } affaire)
        {
            Title = affaire.SuggestedWebTitle;
        }
    }

    [RelayCommand]
    private void UseDefaultMission()
    {
        if (Entry.Affaire is { } affaire)
        {
            Mission = affaire.DefaultMission;
        }
    }

    [RelayCommand]
    private void UseDatabaseCost()
    {
        if (Entry.Affaire is { Cost: > 0 } affaire)
        {
            Cost = CostFormatter.Format(affaire.Cost);
        }
    }

    [RelayCommand]
    private void UseAffaireLocation() => Location = Entry.Affaire?.Location;

    private bool CanUseCoordinates() => GeoPoint.TryParse(Coordinates) is not null;

    [RelayCommand(CanExecute = nameof(CanUseCoordinates))]
    private void UseCoordinates()
    {
        Location = GeoPoint.TryParse(Coordinates);
        Coordinates = string.Empty;
    }

    [RelayCommand]
    private void ClearLocation() => Location = null;

    [RelayCommand]
    private void ShowOnMap()
    {
        if (Location is { } point)
        {
            services.UserInteraction.OpenUrl(OpenStreetMapUrl(point));
        }
    }

    [RelayCommand]
    private void OpenOnWebsite()
    {
        if (PageLink is { } link)
        {
            services.UserInteraction.OpenUrl(link.Url);
        }
    }

    private static string OpenStreetMapUrl(GeoPoint point) => string.Create(
        CultureInfo.InvariantCulture,
        $"https://www.openstreetmap.org/?mlat={point.Latitude}&mlon={point.Longitude}#map=17/{point.Latitude}/{point.Longitude}");
}
