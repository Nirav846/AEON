using Microsoft.Maui.Controls;

namespace Aeon.App.Controls;

/// <summary>
/// Attached property to enable native text selection (long-press + copy menu)
/// on Label and Editor controls. Only intended for reading/detail screens,
/// never for interactive lists or buttons.
/// </summary>
public static class TextSelection
{
    public static readonly BindableProperty IsTextSelectableProperty =
        BindableProperty.CreateAttached(
            "IsTextSelectable",
            typeof(bool),
            typeof(TextSelection),
            false,
            propertyChanged: OnIsTextSelectableChanged);

    public static bool GetIsTextSelectable(BindableObject view)
        => (bool)view.GetValue(IsTextSelectableProperty);

    public static void SetIsTextSelectable(BindableObject view, bool value)
        => view.SetValue(IsTextSelectableProperty, value);

    private static void OnIsTextSelectableChanged(BindableObject bindable, object oldValue, object newValue)
    {
        if (bindable is Label label)
        {
            label.TextSelectable = (bool)newValue;
        }
        else if (bindable is Editor editor)
        {
            editor.IsTextSelectionEnabled = (bool)newValue;
        }
        else if (bindable is Entry entry)
        {
            entry.IsTextSelectionEnabled = (bool)newValue;
        }
    }
}