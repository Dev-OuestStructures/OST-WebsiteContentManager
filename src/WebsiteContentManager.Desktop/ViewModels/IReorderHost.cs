namespace WebsiteContentManager.Desktop.ViewModels;

/// <summary>Liste dont les éléments se réordonnent par glisser-déposer (voir Behaviors/DragReorder).</summary>
public interface IReorderHost
{
    /// <summary>L'élément peut-il être déplacé maintenant ?</summary>
    bool CanDrag(object item);

    /// <summary>L'élément peut-il être déposé à côté de <paramref name="target"/> ?</summary>
    bool CanDrop(object item, object target);

    /// <summary>Place l'élément juste avant ou juste après <paramref name="target"/>.</summary>
    void Reorder(object item, object target, bool after);
}
