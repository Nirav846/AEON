using Microsoft.Maui.Controls;
using System.Reflection;

namespace Aeon.App.Controls;

/// <summary>
/// Attached property to enable native text selection (long-press + copy menu)
/// on Label and Editor controls. Only intended for reading/detail screens,
/// never for interactive lists or buttons.
/// Uses reflection for compatibility with MAUI versions that may not have
/// TextSelectable/IsTextSelectionEnabled properties.
/// </summary>
public static class TextSelection
{
    private static readonly PropertyInfo LabelTextSelectableProp =
        typeof(Label).GetProperty("TextSelectable", BindingFlags.Public | BindingFlags.Instance);

    private static readonly PropertyInfo EditorIsTextSelectionEnabledProp =
        typeof(Editor).GetProperty("IsTextSelectionEnabled", BindingFlags.Public | BindingFlags.Instance);

    private static readonly PropertyInfo EntryIsTextSelectionEnabledProp =
        typeof(Entry).GetProperty("IsTextSelectionEnabled", BindingFlags.Public | BindingFlags.Instance);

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
        bool enabled = (bool)newValue;

        if (bindable is Label label && LabelTextSelectableProp != null)
        {
            LabelTextSelectableProp.SetValue(label, enabled);
        }
        else if (bindable is Editor editor && EditorIsTextSelectionEnabledProp != null)
        {
            EditorIsTextSelectionEnabledProp.SetValue(editor, enabled);
        }
        else if (bindable is Entry entry && EntryIsTextSelectionEnabledProp != null)
        {
            EntryIsTextSelectionEnabledProp.SetValue(entry, enabled);
        }
    }
}