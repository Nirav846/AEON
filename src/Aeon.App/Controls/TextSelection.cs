using Microsoft.Maui.Controls;

namespace Aeon.App.Controls;

/// <summary>
/// Attached property to enable native text selection (long-press + copy menu)
/// on Label controls. Only intended for reading/detail screens,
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
        if (bindable is not Label label) return;
        label.Loaded -= OnLabelLoaded;
        if (!(bool)newValue) return;
        label.Loaded += OnLabelLoaded;
        if (label.IsLoaded) Apply(label);
    }

    private static void OnLabelLoaded(object? sender, EventArgs e)
    {
        if (sender is Label label) Apply(label);
    }

    private static void Apply(Label label)
    {
        // A selectable TextView swallows taps, so leave tappable rows alone.
        for (Element? element = label; element is not null and not Page; element = element.Parent)
        {
            if (element is View view && view.GestureRecognizers.OfType<TapGestureRecognizer>().Any()) return;
        }
#if ANDROID
        if (label.Handler?.PlatformView is global::Android.Widget.TextView textView)
        {
            textView.SetTextIsSelectable(true);
        }
#endif
    }
}
