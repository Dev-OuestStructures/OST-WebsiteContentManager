using Avalonia;
using Avalonia.Controls;

namespace WebsiteContentManager.Desktop.Behaviors;

/// <summary>
/// Donne à un élément la classe de style portant le nom d'un état (« Online »,
/// « Excellente »…) : les couleurs restent dans les styles et suivent le thème.
/// </summary>
public static class StateClass
{
    public static readonly AttachedProperty<object?> ValueProperty =
        AvaloniaProperty.RegisterAttached<Control, object?>("Value", typeof(StateClass));

    static StateClass() => ValueProperty.Changed.AddClassHandler<Control>((control, change) =>
    {
        if (change.OldValue is Enum before)
        {
            control.Classes.Remove(before.ToString());
        }

        if (change.NewValue is Enum after)
        {
            control.Classes.Add(after.ToString());
        }
    });

    public static object? GetValue(Control control) => control.GetValue(ValueProperty);

    public static void SetValue(Control control, object? value) => control.SetValue(ValueProperty, value);
}
