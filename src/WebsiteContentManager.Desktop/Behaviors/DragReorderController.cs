using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using WebsiteContentManager.Desktop.ViewModels;

namespace WebsiteContentManager.Desktop.Behaviors;

/// <summary>
/// Déroulé d'un glisser-déposer dans une liste : seuil de départ, image de
/// l'élément sous le pointeur, trait d'insertion, défilement automatique près
/// des bords, annulation par Échap.
/// </summary>
internal sealed class DragReorderController
{
    /// <summary>Classe posée sur l'élément déplacé (estompé par le thème).</summary>
    private const string DraggedClass = "dragged";

    private const double StartDistance = 6;
    private const double ScrollEdge = 56;
    private const double MaxScrollStep = 22;
    private const double IndicatorThickness = 3;
    /// <summary>Demi-intervalle entre deux vignettes : le trait s'affiche au milieu.</summary>
    private const double TileGap = 6;

    private readonly ItemsControl list;
    private readonly DispatcherTimer scrollTimer;

    // Appui en cours (pas encore un glisser).
    private object? pressedItem;
    private Point pressedAt;

    private Drag? drag;

    public DragReorderController(ItemsControl list)
    {
        this.list = list;
        scrollTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        scrollTimer.Tick += (_, _) => AutoScroll();
        // En descente (tunnel) : la sélection au clic continue de fonctionner.
        list.AddHandler(InputElement.PointerPressedEvent, OnPressed, RoutingStrategies.Tunnel);
        list.AddHandler(InputElement.PointerMovedEvent, OnMoved, RoutingStrategies.Tunnel);
        list.AddHandler(InputElement.PointerReleasedEvent, OnReleased, RoutingStrategies.Tunnel);
        list.PointerCaptureLost += (_, _) => Finish(drop: false);
        list.DetachedFromVisualTree += (_, _) => Finish(drop: false);
        // Liste virtualisée : les conteneurs changent d'élément pendant le défilement.
        list.ContainerPrepared += (_, e) => MarkContainer(e.Container, drag is not null && list.ItemFromContainer(e.Container) == drag.Item);
        list.ContainerClearing += (_, e) => MarkContainer(e.Container, isDragged: false);
    }

    /// <summary>Élément en cours de déplacement et ses visuels dans la couche supérieure de la fenêtre.</summary>
    private sealed class Drag
    {
        public required object Item { get; init; }
        public required IReorderHost Host { get; init; }
        public required OverlayLayer Layer { get; init; }
        public required Border Ghost { get; init; }
        public required RenderTargetBitmap Snapshot { get; init; }
        public required Border Indicator { get; init; }
        /// <summary>Point de l'élément saisi par le pointeur.</summary>
        public required Point GrabOffset { get; init; }
        public ScrollViewer? Scroller { get; init; }
        public TopLevel? TopLevel { get; init; }

        /// <summary>Élément à côté duquel déposer ; null : dépôt impossible ici.</summary>
        public object? Target { get; set; }
        public bool After { get; set; }
        /// <summary>Dernière position du pointeur, dans la couche supérieure.</summary>
        public Point Pointer { get; set; }
    }

    private void OnPressed(object? sender, PointerPressedEventArgs e)
    {
        pressedItem = null;
        // Au doigt, glisser fait défiler la liste.
        if (e.Pointer.Type == PointerType.Touch || !e.GetCurrentPoint(list).Properties.IsLeftButtonPressed)
        {
            return;
        }

        if (FindContainer(e.Source as Visual) is { } container)
        {
            pressedItem = list.ItemFromContainer(container);
            pressedAt = e.GetPosition(list);
            // Pas d'info-bulle par-dessus l'élément que l'on glisse.
            ToolTip.SetServiceEnabled(list, false);
        }
    }

    private void OnMoved(object? sender, PointerEventArgs e)
    {
        if (drag is null)
        {
            var distance = e.GetPosition(list) - pressedAt;
            if (pressedItem is null
                || Math.Max(Math.Abs(distance.X), Math.Abs(distance.Y)) < StartDistance
                || !TryStart(pressedItem, e))
            {
                return;
            }
        }

        drag!.Pointer = e.GetPosition(drag.Layer);
        Update(drag);
        e.Handled = true;
    }

    private void OnReleased(object? sender, PointerReleasedEventArgs e)
    {
        pressedItem = null;
        list.ClearValue(ToolTip.ServiceEnabledProperty);
        if (drag is not null)
        {
            Finish(drop: true);
            e.Pointer.Capture(null);
            e.Handled = true;
        }
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Finish(drop: false);
            e.Handled = true;
        }
    }

    private bool TryStart(object item, PointerEventArgs e)
    {
        var host = DragReorder.GetHost(list);
        if (host is null || !host.CanDrag(item)
            || list.ContainerFromItem(item) is not { } container
            || OverlayLayer.GetOverlayLayer(list) is not { } layer)
        {
            pressedItem = null;
            return false;
        }

        var content = ContentOf(container);
        var snapshot = Capture(content);
        drag = new Drag
        {
            Item = item,
            Host = host,
            Layer = layer,
            Snapshot = snapshot,
            Ghost = new Border
            {
                Classes = { "dragGhost" },
                Width = content.Bounds.Width,
                Height = content.Bounds.Height,
                IsHitTestVisible = false,
                Child = new Image { Source = snapshot, Stretch = Stretch.Fill },
            },
            Indicator = new Border { Classes = { "dropIndicator" }, IsHitTestVisible = false, IsVisible = false },
            GrabOffset = e.GetPosition(content),
            Scroller = list.FindDescendantOfType<ScrollViewer>() ?? list.FindAncestorOfType<ScrollViewer>(),
            TopLevel = TopLevel.GetTopLevel(list),
        };
        layer.Children.Add(drag.Ghost);
        layer.Children.Add(drag.Indicator);
        drag.TopLevel?.AddHandler(InputElement.KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        MarkContainer(container, isDragged: true);
        e.Pointer.Capture(list);
        scrollTimer.Start();
        return true;
    }

    private void Finish(bool drop)
    {
        pressedItem = null;
        if (drag is not { } finished)
        {
            return;
        }

        // Remis à zéro d'abord : relâcher la capture rappelle cette méthode.
        drag = null;
        scrollTimer.Stop();
        list.ClearValue(ToolTip.ServiceEnabledProperty);
        finished.TopLevel?.RemoveHandler(InputElement.KeyDownEvent, OnKeyDown);
        finished.Layer.Children.Remove(finished.Ghost);
        finished.Layer.Children.Remove(finished.Indicator);
        finished.Snapshot.Dispose();
        if (list.ContainerFromItem(finished.Item) is { } container)
        {
            MarkContainer(container, isDragged: false);
        }

        if (drop && finished.Target is { } target)
        {
            finished.Host.Reorder(finished.Item, target, finished.After);
        }
    }

    /// <summary>Replace l'image sous le pointeur et cherche l'emplacement de dépôt le plus proche.</summary>
    private void Update(Drag current)
    {
        Canvas.SetLeft(current.Ghost, current.Pointer.X - current.GrabOffset.X);
        Canvas.SetTop(current.Ghost, current.Pointer.Y - current.GrabOffset.Y);
        current.Target = null;
        current.Indicator.IsVisible = false;

        var isVertical = DragReorder.GetOrientation(list) == Orientation.Vertical;
        if (FindNearest(current, isVertical) is not var (container, bounds)
            || list.ItemFromContainer(container) is not { } target
            || ReferenceEquals(target, current.Item)
            || !current.Host.CanDrop(current.Item, target))
        {
            return;
        }

        current.Target = target;
        current.After = isVertical ? current.Pointer.Y > bounds.Center.Y : current.Pointer.X > bounds.Center.X;
        ShowIndicator(current, bounds, isVertical);
    }

    private (Control Container, Rect Bounds)? FindNearest(Drag current, bool isVertical)
    {
        (Control, Rect)? nearest = null;
        var shortest = double.MaxValue;
        foreach (var container in list.GetRealizedContainers())
        {
            if (BoundsIn(ContentOf(container), current.Layer) is { } bounds
                && Distance(bounds, current.Pointer, isVertical) is var distance
                && distance < shortest)
            {
                shortest = distance;
                nearest = (container, bounds);
            }
        }

        return nearest;
    }

    private static void ShowIndicator(Drag current, Rect target, bool isVertical)
    {
        var indicator = current.Indicator;
        indicator.Width = isVertical ? target.Width - 16 : IndicatorThickness;
        indicator.Height = isVertical ? IndicatorThickness : target.Height;
        var position = isVertical
            ? new Point(target.X + 8, (current.After ? target.Bottom : target.Top) - (IndicatorThickness / 2))
            : new Point((current.After ? target.Right + TileGap : target.Left - TileGap) - (IndicatorThickness / 2), target.Top);
        Canvas.SetLeft(indicator, position.X);
        Canvas.SetTop(indicator, position.Y);

        // Pas de trait par-dessus l'en-tête quand la ligne dépasse de la zone visible.
        indicator.IsVisible = VisibleArea(current) is not { } area || area.Inflate(IndicatorThickness).Contains(position);
    }

    /// <summary>Défilement d'autant plus rapide que le pointeur est proche (ou au-delà) du bord.</summary>
    private void AutoScroll()
    {
        if (drag is not { Scroller: { } scroller } current || VisibleArea(current) is not { } area)
        {
            return;
        }

        var above = area.Top + ScrollEdge - current.Pointer.Y;
        var below = current.Pointer.Y - (area.Bottom - ScrollEdge);
        var depth = above > 0 ? -above : Math.Max(0, below);
        var step = Math.Clamp(depth / ScrollEdge, -1, 1) * MaxScrollStep;
        var limit = Math.Max(0, scroller.Extent.Height - scroller.Viewport.Height);
        var offset = Math.Clamp(scroller.Offset.Y + step, 0, limit);
        if (offset != scroller.Offset.Y)
        {
            scroller.Offset = scroller.Offset.WithY(offset);
            Update(current);
        }
    }

    private static Rect? VisibleArea(Drag current) =>
        current.Scroller is { } scroller ? BoundsIn(scroller, current.Layer) : null;

    private static Rect? BoundsIn(Visual visual, Visual reference) =>
        visual.TranslatePoint(default, reference) is { } origin ? new Rect(origin, visual.Bounds.Size) : null;

    /// <summary>Distance (au carré) du pointeur à un élément ; dans une liste verticale, seule la hauteur compte.</summary>
    private static double Distance(Rect bounds, Point pointer, bool isVertical)
    {
        var dx = isVertical ? 0 : Math.Max(0, Math.Max(bounds.Left - pointer.X, pointer.X - bounds.Right));
        var dy = Math.Max(0, Math.Max(bounds.Top - pointer.Y, pointer.Y - bounds.Bottom));
        return (dx * dx) + (dy * dy);
    }

    /// <summary>Conteneur de l'élément cliqué ; null sur un bouton, qui garde son clic.</summary>
    private Control? FindContainer(Visual? source)
    {
        for (var visual = source; visual is not null && visual != list; visual = visual.GetVisualParent())
        {
            if (visual is Button)
            {
                return null;
            }

            if (visual is Control control && list.IndexFromContainer(control) >= 0)
            {
                return control;
            }
        }

        return null;
    }

    /// <summary>
    /// Partie visible de l'élément, sans la marge qui sépare les vignettes. Jamais
    /// le conteneur lui-même : sa copie serait vide, car Avalonia la décale de la
    /// place du conteneur dans la liste.
    /// </summary>
    private static Control ContentOf(Control container) =>
        container.GetVisualChildren().OfType<Control>().FirstOrDefault() ?? container;

    private static void MarkContainer(Control container, bool isDragged) => container.Classes.Set(DraggedClass, isDragged);

    /// <summary>
    /// Copie figée de l'élément : le vrai conteneur peut être recyclé par la
    /// virtualisation pendant le défilement.
    /// </summary>
    private static RenderTargetBitmap Capture(Control content)
    {
        var scaling = TopLevel.GetTopLevel(content)?.RenderScaling ?? 1;
        var snapshot = new RenderTargetBitmap(
            PixelSize.FromSize(content.Bounds.Size, scaling),
            new Vector(96 * scaling, 96 * scaling));
        snapshot.Render(content);
        return snapshot;
    }
}
