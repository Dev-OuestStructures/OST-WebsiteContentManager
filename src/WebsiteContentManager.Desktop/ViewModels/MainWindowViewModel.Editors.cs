using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WebsiteContentManager.Domain.Catalog;

namespace WebsiteContentManager.Desktop.ViewModels;

/// <summary>
/// Fiches ouvertes : celle affichée, celles modifiées et pas encore publiées
/// (gardées en mémoire), et les projets sans affaire en cours de création.
/// </summary>
public sealed partial class MainWindowViewModel
{
    private readonly EditorFactory editorFactory;
    private readonly UnpublishedEditors unpublishedEditors = new();
    /// <summary>Projets sans affaire en cours de création : ni dans la base, ni sur le site.</summary>
    private readonly List<CatalogEntry> newProjects = [];

    [ObservableProperty]
    private ProjectEditorViewModel? editor;

    /// <summary>Ouvre la fiche vide d'un projet sans affaire ; celle déjà ouverte si rien n'y est saisi.</summary>
    [RelayCommand]
    private void CreateProject()
    {
        var entry = newProjects.Find(project => !unpublishedEditors.Contains(project.Key));
        if (entry is null)
        {
            entry = CatalogEntry.ForNewProject(DateTime.Today.Year);
            newProjects.Add(entry);
            Catalog.Add(entry);
        }

        Catalog.Reveal(Catalog.Find(entry.Key)!);
    }

    /// <summary>Transmet le catalogue relu aux fiches ouvertes ; celles sans modification d'un projet disparu se ferment.</summary>
    private void UpdateEditors(IReadOnlyList<CatalogEntry> entries, bool isWebsiteAvailable)
    {
        if (!isWebsiteAvailable)
        {
            // Site en panne : projets inconnus, et non supprimés. Les saisies en cours restent telles quelles.
            Editor = Editor is { IsDirty: true } ? Editor : null;
            return;
        }

        var editors = unpublishedEditors.All.ToHashSet();
        if (Editor is not null)
        {
            editors.Add(Editor);
        }

        foreach (var openEditor in editors)
        {
            var fresh = CatalogEntry.FindSame(entries, openEditor.Entry);
            if (fresh is null && !openEditor.IsDirty)
            {
                Editor = null;
                continue;
            }

            openEditor.UpdateFromWebsite(fresh, types, materials);
        }

        unpublishedEditors.ReplaceWith(editors);
    }

    /// <summary>Fiche de la ligne : celle affichée, celle gardée avec ses modifications, ou une nouvelle.</summary>
    private ProjectEditorViewModel EditorFor(CatalogRowViewModel row)
    {
        if (Editor is { } current && current.Entry.Key == row.Key)
        {
            return current;
        }

        if (unpublishedEditors.TryGet(row.Key, out var unpublished))
        {
            return unpublished;
        }

        var created = editorFactory.Create(row.Entry, types, materials);
        Follow(created);
        return created;
    }

    private void Follow(ProjectEditorViewModel editor)
    {
        editor.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(ProjectEditorViewModel.IsDirty))
            {
                OnDirtyChanged(editor);
            }
            else if (args.PropertyName == nameof(ProjectEditorViewModel.Title) && editor.IsNewProject && Catalog.Find(editor.Entry.Key) is { } newRow)
            {
                // Un nouveau projet se reconnaît dans la liste au titre en cours de saisie.
                newRow.DraftTitle = editor.Title;
            }
        };
        editor.PublishedToWebsite += (_, previous) => OnPublished(editor, previous);
        editor.Abandoned += (_, _) => OnAbandoned(editor);
    }

    private void OnDirtyChanged(ProjectEditorViewModel editor)
    {
        unpublishedEditors.Track(editor);
        if (Catalog.Find(editor.Entry.Key) is { } row)
        {
            row.IsModified = editor.IsDirty;
            Catalog.RefreshCounts();
        }

        OnPropertyChanged(nameof(HasPendingChanges));
    }

    private void OnAbandoned(ProjectEditorViewModel editor)
    {
        Editor = Editor == editor ? null : Editor;
        if (newProjects.Remove(editor.Entry))
        {
            Catalog.Remove(editor.Entry.Key);
        }
    }

    /// <param name="previous">Ligne d'avant l'enregistrement : la clé d'un projet créé sans affaire a changé.</param>
    private void OnPublished(ProjectEditorViewModel editor, CatalogEntry previous)
    {
        newProjects.Remove(previous);
        unpublishedEditors.Remove(previous.Key);
        Catalog.Replace(previous.Key, editor.Entry);
        OnPropertyChanged(nameof(HasPendingChanges));

        if (editor.Entry.Project is { } project)
        {
            // Sans effet pour un projet déjà connu ; un nouveau projet prend son rang.
            Catalog.Order.Insert(project.Slug, project.Position);
        }

        Catalog.ApplyFilter();
    }

    /// <summary>Crayon dans la liste : les lignes dont la fiche a des modifications non publiées.</summary>
    private void MarkUnpublishedRows()
    {
        foreach (var row in Catalog.AllRows)
        {
            row.IsModified = unpublishedEditors.Contains(row.Key);
        }

        Catalog.RefreshCounts();
    }
}
