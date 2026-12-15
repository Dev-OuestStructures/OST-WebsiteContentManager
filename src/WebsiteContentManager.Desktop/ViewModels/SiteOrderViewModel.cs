using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WebsiteContentManager.Application.Abstractions;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Desktop.ViewModels;

/// <summary>
/// Ordre des projets sur le site : les déplacements restent en préparation
/// jusqu'à « Enregistrer l'ordre », comme les modifications d'une fiche.
/// </summary>
public sealed partial class SiteOrderViewModel(IWebsiteGateway website) : ObservableObject
{
    private ProjectOrder order = new([]);

    /// <summary>L'ordre en préparation a changé : les rangs affichés sont à relire.</summary>
    public event EventHandler? Changed;

    public bool IsModified => order.IsModified;
    public int Count => order.Count;

    public string Summary => order.PendingMoves > 1
        ? $"{order.PendingMoves} déplacements"
        : "1 déplacement";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(UndoCommand), nameof(ResetCommand))]
    private bool isSaving;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string? error;

    public bool HasError => Error is not null;

    /// <summary>Information sans gravité : l'ordre du site a changé pendant la préparation.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNotice))]
    private string? notice;

    public bool HasNotice => Notice is not null;

    /// <summary>Rang du projet en préparation (0 = premier) ; null s'il n'est pas sur le site.</summary>
    public int? PositionOf(string? slug) =>
        slug is not null && order.PositionOf(slug) is var position and >= 0 ? position : null;

    /// <summary>Ordre lu sur le site ; s'il a changé, les déplacements en cours y sont réappliqués.</summary>
    public void Load(IReadOnlyList<string> slugs)
    {
        if (slugs.SequenceEqual(order.Saved))
        {
            return;
        }

        // Ordre en préparation déjà en ligne : enregistré, mais la réponse n'est pas (encore) arrivée.
        order = slugs.SequenceEqual(order.Current) ? new ProjectOrder(slugs) : order.RebasedOn(slugs);
        Error = null;
        Notice = order.IsModified
            ? "L'ordre a changé sur le site : vos déplacements ont été réappliqués sur ce nouvel ordre. Vérifiez-les avant d'enregistrer."
            : null;
        NotifyChanged();
    }

    public bool MoveTo(string slug, int position) => Apply(order.MoveTo(slug, position));

    public bool MoveNextTo(string slug, string target, bool after) => Apply(order.MoveNextTo(slug, target, after));

    /// <summary>Projet créé sur le site par l'application (sans effet s'il est déjà connu).</summary>
    public void Insert(string slug, int position)
    {
        order.Insert(slug, position);
        NotifyChanged();
    }

    private bool CanEdit() => IsModified && !IsSaving;

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private void Undo() => Apply(order.Undo());

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private void Reset()
    {
        order.Reset();
        Apply(changed: true);
    }

    [RelayCommand]
    private void DismissError() => Error = null;

    [RelayCommand]
    private void DismissNotice() => Notice = null;

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private async Task SaveAsync()
    {
        IsSaving = true;
        Error = null;
        Notice = null;
        var saving = order;
        string[] sent = [.. order.Current];
        try
        {
            await website.ReorderProjectsAsync(sent, saving.Saved, CancellationToken.None);
            // Remplacé pendant l'envoi : un ordre plus récent a déjà été relu sur le site.
            if (ReferenceEquals(order, saving))
            {
                order.MarkSaved(sent);
            }
        }
        catch (Exception exception)
        {
            Error = exception.Message;
        }
        finally
        {
            IsSaving = false;
            NotifyChanged();
        }
    }

    private bool Apply(bool changed)
    {
        if (changed)
        {
            Error = null;
            Notice = null;
            NotifyChanged();
        }

        return changed;
    }

    private void NotifyChanged()
    {
        OnPropertyChanged(nameof(IsModified));
        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(Count));
        SaveCommand.NotifyCanExecuteChanged();
        UndoCommand.NotifyCanExecuteChanged();
        ResetCommand.NotifyCanExecuteChanged();
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
