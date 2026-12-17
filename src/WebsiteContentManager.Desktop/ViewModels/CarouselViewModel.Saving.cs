using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WebsiteContentManager.Application.Editing;
using WebsiteContentManager.Application.Home;

namespace WebsiteContentManager.Desktop.ViewModels;

/// <summary>Enregistrement du diaporama sur le site, et retour à la version du site.</summary>
public sealed partial class CarouselViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanAdd))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(ResetCommand), nameof(RemoveCommand), nameof(MoveUpCommand), nameof(MoveDownCommand))]
    private bool isSaving;

    [ObservableProperty]
    private string saveStep = string.Empty;

    [ObservableProperty]
    private int savePercent;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasErrors))]
    private IReadOnlyList<string> errors = [];

    public bool HasErrors => Errors.Count > 0;

    [ObservableProperty]
    private string? successMessage;

    private bool CanSave() => IsModified && !HasConflict && !IsSaving;

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        var draft = BuildDraft();
        Errors = draft.Validate(site!.MaxSlides);
        if (HasErrors)
        {
            return;
        }

        IsSaving = true;
        await access.WaitAsync();
        try
        {
            if (HasConflict)
            {
                // Le site a changé juste avant : à l'utilisateur de choisir.
                return;
            }

            var progress = new Progress<PublishProgress>(step => (SaveStep, SavePercent) = (step.Step, step.Percent));
            var saved = await publisher.PublishAsync(site, draft, progress, CancellationToken.None);
            site = saved;
            knownImages.UnionWith(saved.Slides.Select(slide => slide.Image));
            Show(CarouselDraft.From(saved));
            SuccessMessage = saved.IsVisible ? "Enregistré : l'accueil est à jour." : "Enregistré : le diaporama est masqué sur l'accueil.";
        }
        catch (DraftInvalidException invalid)
        {
            Errors = invalid.Errors;
        }
        catch (Exception exception)
        {
            Errors = [$"Le site n'a pas enregistré le diaporama : {exception.Message}"];
        }
        finally
        {
            access.Release();
            IsSaving = false;
            NotifyAvailability();
        }
    }

    private bool CanReset() => IsModified && !IsSaving;

    /// <summary>Revient au diaporama du site, éventuellement modifié entre-temps.</summary>
    [RelayCommand(CanExecute = nameof(CanReset))]
    private void Reset() => Show(CarouselDraft.From(site!));
}
