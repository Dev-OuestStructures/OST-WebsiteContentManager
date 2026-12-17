using System.Collections.ObjectModel;

namespace WebsiteContentManager.Desktop.ViewModels;

/// <summary>Déplacements dans une liste affichée (galerie, diaporama, liste des projets).</summary>
internal static class ObservableCollectionExtensions
{
    /// <summary>Déplace l'élément au rang demandé (0 = premier).</summary>
    /// <returns>Faux : élément absent, rang hors de la liste, ou déjà à ce rang.</returns>
    public static bool TryMove<T>(this ObservableCollection<T> items, T item, int target)
    {
        var index = items.IndexOf(item);
        if (index < 0 || target < 0 || target >= items.Count || target == index)
        {
            return false;
        }

        items.Move(index, target);
        return true;
    }

    /// <summary>Glisser-déposer : place l'élément juste avant ou juste après <paramref name="target"/>.</summary>
    public static bool TryMoveNextTo<T>(this ObservableCollection<T> items, T item, T target, bool after)
    {
        var from = items.IndexOf(item);
        var to = items.IndexOf(target);
        // Le retrait de l'élément décale d'un rang ceux qui le suivaient.
        return items.TryMove(item, to + (after ? 1 : 0) - (from < to ? 1 : 0));
    }

    /// <summary>
    /// Donne à la liste affichée le contenu voulu en l'ajustant sur place, ce qui
    /// garde son défilement : quelques lignes ajoutées ou retirées, ou une seule déplacée.
    /// </summary>
    /// <param name="maxAdjustments">Au-delà, mieux vaut remplacer la liste entière.</param>
    /// <returns>Faux : trop de différences, la liste est à remplacer par <paramref name="wanted"/>.</returns>
    public static bool TryUpdateInPlace<T>(this ObservableCollection<T> shown, IReadOnlyList<T> wanted, int maxAdjustments) =>
        shown.SequenceEqual(wanted)
        || (TryAddAndRemove(shown, wanted, maxAdjustments) && (shown.SequenceEqual(wanted) || TryMoveSingle(shown, wanted)));

    private static bool TryAddAndRemove<T>(ObservableCollection<T> shown, IReadOnlyList<T> wanted, int maxAdjustments)
    {
        var shownItems = shown.ToHashSet();
        var wantedItems = wanted.ToHashSet();
        var removed = shown.Where(item => !wantedItems.Contains(item)).ToList();
        var added = wanted.Index().Where(entry => !shownItems.Contains(entry.Item)).ToList();
        if (removed.Count + added.Count > maxAdjustments)
        {
            return false;
        }

        removed.ForEach(item => shown.Remove(item));
        added.ForEach(entry => shown.Insert(Math.Min(entry.Index, shown.Count), entry.Item));
        return true;
    }

    /// <summary>Mêmes éléments, un seul à une autre place. Ne pas appeler sur deux listes identiques.</summary>
    private static bool TryMoveSingle<T>(ObservableCollection<T> shown, IReadOnlyList<T> wanted)
    {
        if (wanted.Count != shown.Count)
        {
            return false;
        }

        var same = EqualityComparer<T>.Default;
        var first = 0;
        while (same.Equals(wanted[first], shown[first]))
        {
            first++;
        }

        var last = wanted.Count - 1;
        while (same.Equals(wanted[last], shown[last]))
        {
            last--;
        }

        if (same.Equals(wanted[last], shown[first]))
        {
            shown.Move(first, last);
        }
        else if (same.Equals(wanted[first], shown[last]))
        {
            shown.Move(last, first);
        }

        return shown.SequenceEqual(wanted);
    }
}
