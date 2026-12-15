using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using WebsiteContentManager.Desktop.ViewModels;

namespace WebsiteContentManager.Desktop.Behaviors;

/// <summary>
/// Réordonnancement par glisser-déposer d'un ItemsControl :
/// <c>b:DragReorder.Host="{Binding}"</c>. La vue-modèle décide de ce qui est
/// permis et effectue le déplacement ; tout le visuel est ici.
/// </summary>
public sealed class DragReorder : AvaloniaObject
{
    public static readonly AttachedProperty<IReorderHost?> HostProperty =
        AvaloniaProperty.RegisterAttached<DragReorder, ItemsControl, IReorderHost?>("Host");

    /// <summary>Vertical : liste ; Horizontal : vignettes côte à côte (avec retour à la ligne).</summary>
    public static readonly AttachedProperty<Orientation> OrientationProperty =
        AvaloniaProperty.RegisterAttached<DragReorder, ItemsControl, Orientation>("Orientation", Orientation.Vertical);

    private static readonly AttachedProperty<DragReorderController?> ControllerProperty =
        AvaloniaProperty.RegisterAttached<DragReorder, ItemsControl, DragReorderController?>("Controller");

    static DragReorder()
    {
        HostProperty.Changed.AddClassHandler<ItemsControl>((list, _) =>
        {
            if (list.GetValue(ControllerProperty) is null)
            {
                list.SetValue(ControllerProperty, new DragReorderController(list));
            }
        });
    }

    private DragReorder()
    {
    }

    public static IReorderHost? GetHost(ItemsControl list) => list.GetValue(HostProperty);
    public static void SetHost(ItemsControl list, IReorderHost? value) => list.SetValue(HostProperty, value);
    public static Orientation GetOrientation(ItemsControl list) => list.GetValue(OrientationProperty);
    public static void SetOrientation(ItemsControl list, Orientation value) => list.SetValue(OrientationProperty, value);
}
