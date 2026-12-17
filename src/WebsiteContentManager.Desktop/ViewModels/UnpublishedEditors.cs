using System.Diagnostics.CodeAnalysis;

namespace WebsiteContentManager.Desktop.ViewModels;

/// <summary>
/// Fiches modifiées et pas encore publiées, retrouvées par la clé de leur
/// ligne : elles restent en mémoire quand l'utilisateur passe à une autre ligne.
/// </summary>
internal sealed class UnpublishedEditors
{
    private readonly Dictionary<string, ProjectEditorViewModel> byKey = [];

    public IEnumerable<ProjectEditorViewModel> All => byKey.Values;

    /// <summary>Fiches qui ont encore des modifications (une fiche tout juste publiée peut rester un instant).</summary>
    public int DirtyCount => byKey.Values.Count(editor => editor.IsDirty);

    public bool Contains(string key) => byKey.ContainsKey(key);

    public bool TryGet(string key, [MaybeNullWhen(false)] out ProjectEditorViewModel editor) => byKey.TryGetValue(key, out editor);

    /// <summary>Garde la fiche tant qu'elle a des modifications, l'oublie sinon.</summary>
    public void Track(ProjectEditorViewModel editor)
    {
        if (editor.IsDirty)
        {
            byKey[editor.Entry.Key] = editor;
        }
        else
        {
            byKey.Remove(editor.Entry.Key);
        }
    }

    public void Remove(string key) => byKey.Remove(key);

    /// <summary>
    /// Après une relecture du site : ne garde que ces fiches, sous leur clé du
    /// moment (un projet renommé ou relié à une affaire a changé de ligne).
    /// </summary>
    public void ReplaceWith(IEnumerable<ProjectEditorViewModel> editors)
    {
        byKey.Clear();
        foreach (var editor in editors)
        {
            Track(editor);
        }
    }
}
