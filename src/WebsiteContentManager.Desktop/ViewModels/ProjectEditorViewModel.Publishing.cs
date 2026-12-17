using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WebsiteContentManager.Application.Editing;

namespace WebsiteContentManager.Desktop.ViewModels;

/// <summary>Enregistrement de la fiche sur le site, et retour au contenu du site.</summary>
public sealed partial class ProjectEditorViewModel
{
    public string PublishLabel => IsOnWebsite ? "Enregistrer sur le site" : "Publier sur le site";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasErrors))]
    private IReadOnlyList<string> errors = [];

    public bool HasErrors => Errors.Count > 0;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PublishCommand), nameof(ResetCommand))]
    private bool isPublishing;

    [ObservableProperty]
    private string publishStep = string.Empty;

    [ObservableProperty]
    private int publishPercent;

    [ObservableProperty]
    private string? successMessage;

    public string ResetLabel => IsNewProject ? "Abandonner" : "Annuler";
    public string ResetDetails => IsNewProject ? "Ne pas créer ce projet" : "Revenir au contenu du site";

    /// <summary>Jamais avant d'avoir choisi entre sa version et celle du site.</summary>
    private bool CanPublish() => IsDirty && !IsPublishing && !HasConflict;

    [RelayCommand(CanExecute = nameof(CanPublish))]
    private async Task PublishAsync()
    {
        var draft = BuildDraft();
        Errors = DraftValidator.Validate(draft, hasCurrentCover: IsOnWebsite);
        if (HasErrors)
        {
            return;
        }

        IsPublishing = true;
        var progress = new Progress<PublishProgress>(step => (PublishStep, PublishPercent) = (step.Step, step.Percent));
        try
        {
            var project = await services.Publisher.PublishAsync(Entry, draft, progress, CancellationToken.None);
            RememberUploads(draft.Gallery, project.Content.Gallery);
            var previous = Entry;
            Entry = Entry.WithProject(project);
            LoadDraft(DraftFactory.Create(Entry));
            SuccessMessage = project.Content.Published ? "Publié : la fiche est en ligne." : "Enregistré : le projet est masqué sur le site.";
            PublishedToWebsite?.Invoke(this, previous);
        }
        catch (DraftInvalidException invalid)
        {
            Errors = invalid.Errors;
        }
        catch (Exception exception)
        {
            Errors = [$"Le site n'a pas enregistré la fiche : {exception.Message}"];
        }
        finally
        {
            IsPublishing = false;
        }
    }

    private bool CanReset() => (IsDirty || IsNewProject) && !IsPublishing;

    /// <summary>Revient au contenu du site, éventuellement modifié entre-temps ; abandonne un projet en cours de création.</summary>
    [RelayCommand(CanExecute = nameof(CanReset))]
    private void Reset()
    {
        if (IsGone || IsNewProject)
        {
            IsDirty = false;
            Abandoned?.Invoke(this, EventArgs.Empty);
            return;
        }

        LoadDraft(initialDraft);
    }
}
