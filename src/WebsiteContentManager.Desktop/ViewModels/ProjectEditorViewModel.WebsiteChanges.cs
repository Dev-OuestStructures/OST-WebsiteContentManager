using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WebsiteContentManager.Application.Editing;
using WebsiteContentManager.Domain.Catalog;
using WebsiteContentManager.Domain.Website;

namespace WebsiteContentManager.Desktop.ViewModels;

/// <summary>
/// Changements faits sur le site pendant la saisie : sans modification en
/// cours, la fiche les affiche ; sinon, l'utilisateur choisit la version à garder.
/// </summary>
public sealed partial class ProjectEditorViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasConflict), nameof(ConflictMessage), nameof(IsGone), nameof(AcceptWebsiteLabel))]
    [NotifyCanExecuteChangedFor(nameof(PublishCommand), nameof(KeepMineCommand))]
    private WebsiteConflict conflict;

    public bool HasConflict => Conflict != WebsiteConflict.None;

    /// <summary>Projet supprimé, sans affaire pour le recréer : la fiche ne peut plus être enregistrée.</summary>
    public bool IsGone => Conflict == WebsiteConflict.Removed && Entry.Project is not null;

    public string AcceptWebsiteLabel => IsGone ? "Fermer la fiche" : "Prendre la version du site";

    public string? ConflictMessage => Conflict switch
    {
        WebsiteConflict.Modified => "Cette fiche a été modifiée sur le site pendant que vous la modifiiez. Choisissez la version à garder avant d'enregistrer.",
        WebsiteConflict.Removed when IsGone => "Ce projet a été supprimé du site : vos modifications ne peuvent plus être enregistrées.",
        WebsiteConflict.Removed => "Ce projet a été supprimé du site pendant que vous le modifiiez. Vous pouvez garder vos textes pour le publier à nouveau.",
        _ => null,
    };

    /// <summary>
    /// Données relues sur le site. Sans modification en cours, la fiche les
    /// affiche ; sinon, rien n'est remplacé sans l'accord de l'utilisateur.
    /// </summary>
    /// <param name="fresh">null : le projet n'est plus sur le site.</param>
    public void UpdateFromWebsite(CatalogEntry? fresh, IReadOnlyList<Category> types, IReadOnlyList<Category> materials)
    {
        if (IsPublishing)
        {
            // La réponse à l'enregistrement en cours apportera le contenu à jour.
            return;
        }

        if (fresh is null)
        {
            Conflict = WebsiteConflict.Removed;
            return;
        }

        var wasOnWebsite = IsOnWebsite;
        var hasSameContent = HasSameWebsiteContent(fresh);
        var hasSameAffaire = ReferenceEquals(Entry.Affaire, fresh.Affaire);
        var hasSameCategories = typeCategories.SequenceEqual(types) && materialCategories.SequenceEqual(materials);
        typeCategories = types;
        materialCategories = materials;
        Entry = fresh;
        if (hasSameContent && hasSameAffaire && hasSameCategories)
        {
            return;
        }

        var websiteDraft = DraftFactory.Create(fresh);
        if (!IsDirty)
        {
            LoadDraft(websiteDraft);
            return;
        }

        initialDraft = websiteDraft;
        if (!hasSameCategories)
        {
            // Nouvelles catégories du site, en gardant les cases cochées par l'utilisateur.
            isLoadingDraft = true;
            RebuildChoices(BuildDraft());
            isLoadingDraft = false;
        }

        if (!hasSameContent)
        {
            Conflict = wasOnWebsite && !IsOnWebsite ? WebsiteConflict.Removed : WebsiteConflict.Modified;
            UpdateQuality();
            _ = LoadCoverPhotoAsync();
        }

        UpdateChanges();
    }

    private bool HasSameWebsiteContent(CatalogEntry fresh) =>
        Entry.Project is { } before && fresh.Project is { } after
            ? before.Content.HasSameContentAs(after.Content)
            : IsOnWebsite == (fresh.Project is not null);

    private bool CanKeepMine() => HasConflict && !IsGone;

    /// <summary>Garde la saisie : le prochain enregistrement remplacera la version du site.</summary>
    [RelayCommand(CanExecute = nameof(CanKeepMine))]
    private void KeepMine()
    {
        // Photos retirées du site entre-temps : leurs fichiers ont pu y être supprimés.
        var online = Entry.Project?.Content.AllImages.Select(image => image.Ref).ToHashSet() ?? [];
        var removed = Gallery.Where(tile => tile.Image is DraftImage.Online { Image.Ref: var reference } && !online.Contains(reference));
        foreach (var tile in removed.ToList())
        {
            Remove(tile);
        }

        Conflict = WebsiteConflict.None;
        UpdateChanges();
    }
}
