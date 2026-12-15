namespace WebsiteContentManager.Domain.Website;

/// <summary>
/// Ordre d'affichage des projets sur le site : l'ordre enregistré, et l'ordre
/// en préparation avec ses déplacements annulables un par un.
/// </summary>
public sealed class ProjectOrder
{
    private readonly Stack<Move> history = new();
    private List<string> saved;
    private List<string> current;
    private Dictionary<string, int> positions = [];

    /// <summary>Déplacement annulable, et rejouable sur un autre ordre grâce à ses voisins d'arrivée.</summary>
    /// <param name="Before">Ordre avant le déplacement.</param>
    /// <param name="Previous">Projet placé juste avant ; null : arrivé en premier.</param>
    /// <param name="Next">Projet placé juste après ; null : arrivé en dernier.</param>
    private sealed record Move(IReadOnlyList<string> Before, string Slug, string? Previous, string? Next);

    public ProjectOrder(IEnumerable<string> slugs)
    {
        saved = [.. slugs];
        current = [.. saved];
        IndexPositions();
    }

    /// <summary>Ordre actuellement sur le site.</summary>
    public IReadOnlyList<string> Saved => saved;

    /// <summary>Ordre en préparation.</summary>
    public IReadOnlyList<string> Current => current;

    public int Count => current.Count;

    /// <summary>Nombre de déplacements pas encore enregistrés.</summary>
    public int PendingMoves => history.Count;

    public bool IsModified => history.Count > 0;

    /// <summary>Rang du projet (0 = premier) ; -1 s'il n'est pas sur le site.</summary>
    public int PositionOf(string slug) => positions.GetValueOrDefault(slug, -1);

    /// <summary>Place un projet au rang indiqué (borné) ; faux si rien ne change.</summary>
    public bool MoveTo(string slug, int position)
    {
        var from = PositionOf(slug);
        var to = Math.Clamp(position, 0, Math.Max(0, Count - 1));
        if (from < 0 || from == to)
        {
            return false;
        }

        string[] before = [.. current];
        current.RemoveAt(from);
        current.Insert(to, slug);
        history.Push(new Move(before, slug, current.ElementAtOrDefault(to - 1), current.ElementAtOrDefault(to + 1)));
        AfterChange();
        return true;
    }

    /// <summary>
    /// Place un projet juste avant ou juste après un autre. Le repère est un
    /// projet et non un rang : le résultat est juste même dans une liste filtrée.
    /// </summary>
    public bool MoveNextTo(string slug, string target, bool after)
    {
        var from = PositionOf(slug);
        var to = PositionOf(target);
        if (from < 0 || to < 0 || from == to)
        {
            return false;
        }

        // Le retrait du projet décale d'un rang ceux qui le suivaient.
        return MoveTo(slug, to + (after ? 1 : 0) - (from < to ? 1 : 0));
    }

    /// <summary>Annule le dernier déplacement.</summary>
    public bool Undo()
    {
        if (!history.TryPop(out var move))
        {
            return false;
        }

        current = [.. move.Before];
        IndexPositions();
        return true;
    }

    /// <summary>Revient à l'ordre enregistré sur le site.</summary>
    public void Reset()
    {
        history.Clear();
        current = [.. saved];
        IndexPositions();
    }

    /// <summary>L'ordre <paramref name="slugs"/> vient d'être enregistré sur le site.</summary>
    public void MarkSaved(IReadOnlyList<string> slugs)
    {
        saved = [.. slugs];
        history.Clear();
        IndexPositions();
    }

    /// <summary>Projet créé sur le site entre-temps : ajouté sans perdre les déplacements en cours.</summary>
    public void Insert(string slug, int position)
    {
        if (positions.ContainsKey(slug))
        {
            return;
        }

        var moves = history.Reverse().Select(move => move with { Before = Inserted(move.Before, slug, position) }).ToList();
        history.Clear();
        moves.ForEach(history.Push);
        saved = Inserted(saved, slug, position);
        current = Inserted(current, slug, position);
        IndexPositions();
    }

    /// <summary>
    /// L'ordre a changé sur le site : même préparation, rejouée sur ce nouvel
    /// ordre. Chaque projet retrouve ses voisins ; un projet supprimé est ignoré.
    /// </summary>
    public ProjectOrder RebasedOn(IEnumerable<string> slugs)
    {
        var rebased = new ProjectOrder(slugs);
        foreach (var move in history.Reverse())
        {
            rebased.Replay(move);
        }

        return rebased;
    }

    private void Replay(Move move)
    {
        if (move.Previous is null)
        {
            MoveTo(move.Slug, 0);
        }
        else if (move.Next is null)
        {
            MoveTo(move.Slug, Count - 1);
        }
        else if (PositionOf(move.Previous) >= 0)
        {
            MoveNextTo(move.Slug, move.Previous, after: true);
        }
        else
        {
            MoveNextTo(move.Slug, move.Next, after: false);
        }
    }

    private static List<string> Inserted(IEnumerable<string> order, string slug, int position)
    {
        var result = order.ToList();
        result.Insert(Math.Clamp(position, 0, result.Count), slug);
        return result;
    }

    private void AfterChange()
    {
        IndexPositions();
        if (current.SequenceEqual(saved))
        {
            // Retour à la case départ : plus rien à enregistrer.
            history.Clear();
        }
    }

    private void IndexPositions() =>
        positions = current.Select((slug, index) => (slug, index)).ToDictionary(item => item.slug, item => item.index);
}
