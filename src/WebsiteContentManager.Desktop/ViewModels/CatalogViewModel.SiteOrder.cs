using CommunityToolkit.Mvvm.Input;

namespace WebsiteContentManager.Desktop.ViewModels;

/// <summary>
/// Ordre des projets sur le site, changé depuis la liste : glisser-déposer,
/// Alt+↑ / Alt+↓ et menu contextuel. Seulement dans le tri « Ordre du site ».
/// </summary>
public sealed partial class CatalogViewModel
{
    private bool CanMove(CatalogRowViewModel? row) => IsSiteOrder && !Order.IsSaving && row?.Position is not null;

    private bool CanMoveSelected() => CanMove(SelectedRow);

    bool IReorderHost.CanDrag(object item) => CanMove(item as CatalogRowViewModel);

    bool IReorderHost.CanDrop(object item, object target) => CanMove(target as CatalogRowViewModel);

    void IReorderHost.Reorder(object item, object target, bool after)
    {
        if (item is CatalogRowViewModel { Slug: { } slug } row
            && target is CatalogRowViewModel { Slug: { } targetSlug }
            && CanMove(row))
        {
            Order.MoveNextTo(slug, targetSlug, after);
        }
    }

    /// <summary>Monte d'une ligne visible, même dans une liste filtrée.</summary>
    [RelayCommand(CanExecute = nameof(CanMoveSelected))]
    private void MoveUp() => MoveSelectedBy(-1);

    /// <summary>Descend d'une ligne visible, même dans une liste filtrée.</summary>
    [RelayCommand(CanExecute = nameof(CanMoveSelected))]
    private void MoveDown() => MoveSelectedBy(+1);

    [RelayCommand(CanExecute = nameof(CanMoveSelected))]
    private void MoveFirst() => MoveSelected(slug => Order.MoveTo(slug, 0));

    [RelayCommand(CanExecute = nameof(CanMoveSelected))]
    private void MoveLast() => MoveSelected(slug => Order.MoveTo(slug, Order.Count - 1));

    [RelayCommand(CanExecute = nameof(CanMoveSelected))]
    private async Task MoveToPositionAsync()
    {
        if (SelectedRow is not { Position: { } position } row)
        {
            return;
        }

        var rank = await userInteraction.AskNumberAsync(
            "Placer à une position",
            $"Position de « {row.Title} » sur le site (1 = en premier, {Order.Count} = en dernier) :",
            position + 1, 1, Order.Count, "Placer");
        if (rank is { } value)
        {
            MoveSelected(slug => Order.MoveTo(slug, value - 1));
        }
    }

    private void MoveSelectedBy(int offset)
    {
        var index = VisibleRows.IndexOf(SelectedRow!) + offset;
        if (index >= 0 && index < VisibleRows.Count && VisibleRows[index].Slug is { } target)
        {
            MoveSelected(slug => Order.MoveNextTo(slug, target, after: offset > 0));
        }
    }

    /// <param name="move">Déplacement à faire ; vrai s'il a changé l'ordre.</param>
    private void MoveSelected(Func<string, bool> move)
    {
        if (SelectedRow is { Slug: { } slug } row && move(slug))
        {
            RowRevealed?.Invoke(this, row);
        }
    }

    private void OnOrderChanged()
    {
        RefreshPositions();
        NotifyMoveCommands();
        if (IsSiteOrder)
        {
            var selected = SelectedRow;
            ShowRows(ComputeVisibleRows());
            SelectedRow = selected;
        }
    }

    private void RefreshPositions()
    {
        foreach (var row in allRows)
        {
            row.Position = Order.PositionOf(row.Slug);
        }
    }

    private void NotifyMoveCommands()
    {
        MoveUpCommand.NotifyCanExecuteChanged();
        MoveDownCommand.NotifyCanExecuteChanged();
        MoveFirstCommand.NotifyCanExecuteChanged();
        MoveLastCommand.NotifyCanExecuteChanged();
        MoveToPositionCommand.NotifyCanExecuteChanged();
    }
}
