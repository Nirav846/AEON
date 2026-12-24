using Aeon.App.Services;
using Microsoft.Extensions.DependencyInjection;
using Aeon.Data;
using static Aeon.App.Services.ThemeBindings;

namespace Aeon.App.Pages;

public partial class SportsAndRolesPage : ContentPage
{
    private readonly BundleService? _bundle;
    private HashSet<string> _hiddenSports = new(StringComparer.Ordinal);
    private HashSet<string> _hiddenRoles = new(StringComparer.Ordinal);

    public SportsAndRolesPage()
    {
        InitializeComponent();
        _bundle = Application.Current?.Handler?.MauiContext?.Services?.GetService<BundleService>();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_bundle is not null && _bundle.Data is null)
        {
            await _bundle.LoadAsync();
        }
        Build();
    }

    private void Build()
    {
        _hiddenSports = new(SportVisibility.GetHiddenSports(AppPrefs.Instance), StringComparer.Ordinal);
        _hiddenRoles = new(SportVisibility.GetHiddenRoles(AppPrefs.Instance), StringComparer.Ordinal);

        // The header card stays in XAML; everything after it is rebuilt.
        while (RootLayout.Children.Count > 1)
        {
            RootLayout.Children.RemoveAt(RootLayout.Children.Count - 1);
        }
        UpdateShowAll();

        foreach (var (sport, roles) in SportVisibility.Catalog(_bundle?.Data))
        {
            var stack = new VerticalStackLayout { Spacing = 6 };
            var roleSwitches = new List<Switch>();

            var sportSwitch = new Switch { IsToggled = !_hiddenSports.Contains(sport) };
            sportSwitch.Toggled += (_, e) =>
            {
                Set(_hiddenSports, sport, e.Value);
                foreach (var s in roleSwitches) s.IsEnabled = e.Value;
                SportVisibility.SaveHiddenSports(AppPrefs.Instance, _hiddenSports);
                UpdateShowAll();
            };
            stack.Add(Row(sport, sportSwitch, isSport: true));

            foreach (var role in roles)
            {
                var key = $"{sport}|{role}";
                var roleSwitch = new Switch
                {
                    IsToggled = !_hiddenRoles.Contains(key),
                    IsEnabled = !_hiddenSports.Contains(sport),
                };
                roleSwitch.Toggled += (_, e) =>
                {
                    Set(_hiddenRoles, key, e.Value);
                    SportVisibility.SaveHiddenRoles(AppPrefs.Instance, _hiddenRoles);
                    UpdateShowAll();
                };
                roleSwitches.Add(roleSwitch);
                stack.Add(Row(role, roleSwitch, isSport: false));
            }

            RootLayout.Children.Add(new Border
            {
                Style = (Style)Application.Current!.Resources["CardBorder"],
                Content = stack,
            });
        }
    }

    private static Grid Row(string text, Switch toggle, bool isSport)
    {
        var grid = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
            ColumnSpacing = 12,
            MinimumHeightRequest = 44,
            Margin = new Thickness(isSport ? 0 : 20, 0, 0, 0),
        };
        var label = new Label { Text = text, VerticalOptions = LayoutOptions.Center };
        if (isSport)
        {
            label.Style = (Style)Application.Current!.Resources["CardTitle"];
        }
        else
        {
            BindThemeColor(label, Label.TextColorProperty, "TextSecondaryLight", "TextSecondaryDark");
        }
        toggle.VerticalOptions = LayoutOptions.Center;
        grid.Add(label, 0, 0);
        grid.Add(toggle, 1, 0);
        return grid;
    }

    private static void Set(HashSet<string> hidden, string key, bool visible)
    {
        if (visible) hidden.Remove(key);
        else hidden.Add(key);
    }

    private void UpdateShowAll()
        => ShowAllButton.IsVisible = _hiddenSports.Count > 0 || _hiddenRoles.Count > 0;

    private void OnShowAllClicked(object? sender, EventArgs e)
    {
        SportVisibility.SaveHiddenSports(AppPrefs.Instance, new HashSet<string>());
        SportVisibility.SaveHiddenRoles(AppPrefs.Instance, new HashSet<string>());
        Build();
    }
}
