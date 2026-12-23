using Aeon.App.Services;
using Aeon.Data;
using Microsoft.Maui.Storage;
using Microsoft.Extensions.DependencyInjection;
using static Aeon.App.Services.ThemeBindings;

namespace Aeon.App.Pages;

public partial class SportsAndRolesPage : ContentPage
{
    private readonly BundleService? _bundle;
    private readonly List<string> _sports = new() { "Bodybuilding", "Cricket", "Tennis", "Badminton", "Pickleball", "Volleyball", "Hyrox" };
    private readonly Dictionary<string, string[]> _sportRoles = new(StringComparer.Ordinal)
    {
        ["Cricket"] = new[] { "Pacer", "Spinner", "Batsman", "WK" },
        ["Bodybuilding"] = Array.Empty<string>(),
        ["Tennis"] = Array.Empty<string>(),
        ["Badminton"] = Array.Empty<string>(),
        ["Pickleball"] = Array.Empty<string>(),
        ["Volleyball"] = Array.Empty<string>(),
        ["Hyrox"] = Array.Empty<string>(),
    };
    private readonly HashSet<string> _hiddenSports = new(StringComparer.Ordinal);
    private readonly HashSet<string> _hiddenRoles = new(StringComparer.Ordinal);

    public SportsAndRolesPage()
    {
        InitializeComponent();
        var services = Application.Current?.Handler?.MauiContext?.Services;
        _bundle = services?.GetService<BundleService>();
        LoadHidden();
        Build();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_bundle?.Data is null)
        {
            if (_bundle is not null)
            {
                await _bundle.LoadAsync();
            }
        }
        LoadHidden();
        Build();
    }

    private void LoadHidden()
    {
        _hiddenSports.Clear();
        _hiddenRoles.Clear();

        var sportsCsv = Preferences.Default.Get("visibility.hidden_sports", string.Empty);
        if (!string.IsNullOrWhiteSpace(sportsCsv))
        {
            foreach (var s in sportsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                _hiddenSports.Add(s);
        }

        var rolesCsv = Preferences.Default.Get("visibility.hidden_roles", string.Empty);
        if (!string.IsNullOrWhiteSpace(rolesCsv))
        {
            foreach (var r in rolesCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                _hiddenRoles.Add(r);
        }
    }

    private void SaveHidden()
    {
        var sportsCsv = string.Join(',', _hiddenSports.OrderBy(x => x, StringComparer.Ordinal));
        Preferences.Default.Set("visibility.hidden_sports", sportsCsv);

        var rolesCsv = string.Join(',', _hiddenRoles.OrderBy(x => x, StringComparer.Ordinal));
        Preferences.Default.Set("visibility.hidden_roles", rolesCsv);
    }

    private void Build()
    {
        var root = RootLayout;
        root.Children.Clear();

        // Header card
        var headerCard = new Border
        {
            Style = (Style)Application.Current!.Resources["CardBorder"],
        };
        var headerStack = new VerticalStackLayout { Spacing = 10 };
        headerStack.Add(new Label { Text = "Sports and roles", Style = (Style)Application.Current.Resources["CardTitle"] });
        headerStack.Add(new Label { Text = "Hide sports or roles you don't need. Hidden items are removed from browse lists, search, pickers, and counts. Universal (\"All\") is always shown.", Style = (Style)Application.Current.Resources["CardSubtitle"] });
        var showAllButton = new Button
        {
            Text = "Show all",
            HorizontalOptions = LayoutOptions.Start,
        };
        showAllButton.Clicked += OnShowAllClicked;
        showAllButton.IsVisible = _hiddenSports.Count > 0 || _hiddenRoles.Count > 0;
        headerStack.Add(showAllButton);
        headerCard.Content = headerStack;
        root.Children.Add(headerCard);

        // One card per sport
        foreach (var sport in _sports)
        {
            var sportCard = new Border
            {
                Style = (Style)Application.Current!.Resources["CardBorder"],
            };
            var sportStack = new VerticalStackLayout { Spacing = 10 };

            var sportSwitch = new Switch
            {
                IsToggled = !_hiddenSports.Contains(sport),
                HorizontalOptions = LayoutOptions.End,
            };
            sportSwitch.Toggled += (_, e) => OnSportToggled(sport, e.Value);

            var sportHeader = new HorizontalStackLayout { Spacing = 12 };
            sportHeader.Add(new Label { Text = sport, Style = (Style)Application.Current.Resources["CardTitle"], VerticalOptions = LayoutOptions.Center });
            sportHeader.Add(sportSwitch);
            sportStack.Add(sportHeader);

            if (_sportRoles.TryGetValue(sport, out var roles) && roles.Length > 0)
            {
                var rolesLabel = new Label { Text = "Roles", FontSize = 12, Margin = new Thickness(24, 0, 0, 0) };
                BindThemeColor(rolesLabel, Label.TextColorProperty, "TextSecondaryLight", "TextSecondaryDark");
                sportStack.Add(rolesLabel);

                foreach (var role in roles)
                {
                    var roleKey = $"{sport}|{role}";
                    var roleSwitch = new Switch
                    {
                        IsToggled = !_hiddenRoles.Contains(roleKey),
                        HorizontalOptions = LayoutOptions.End,
                        IsEnabled = !_hiddenSports.Contains(sport), // Disable if sport is hidden
                    };
                    roleSwitch.Toggled += (_, e) => OnRoleToggled(roleKey, e.Value);

                    var roleHeader = new HorizontalStackLayout { Spacing = 12, Margin = new Thickness(24, 0, 0, 0) };
                    roleHeader.Add(new Label { Text = role, VerticalOptions = LayoutOptions.Center });
                    roleHeader.Add(roleSwitch);
                    sportStack.Add(roleHeader);
                }
            }

            sportCard.Content = sportStack;
            root.Children.Add(sportCard);
        }

        // Update show all button visibility
        showAllButton.IsVisible = _hiddenSports.Count > 0 || _hiddenRoles.Count > 0;
    }

    private void OnSportToggled(string sport, bool isOn)
    {
        if (isOn)
            _hiddenSports.Remove(sport);
        else
            _hiddenSports.Add(sport);

        SaveHidden();
        Build();
        RefreshBundleIfLoaded();
    }

    private void OnRoleToggled(string roleKey, bool isOn)
    {
        if (isOn)
            _hiddenRoles.Remove(roleKey);
        else
            _hiddenRoles.Add(roleKey);

        SaveHidden();
        Build();
        RefreshBundleIfLoaded();
    }

    private void OnShowAllClicked(object? sender, EventArgs e)
    {
        _hiddenSports.Clear();
        _hiddenRoles.Clear();
        SaveHidden();
        Build();
        RefreshBundleIfLoaded();
    }

    private void RefreshBundleIfLoaded()
    {
        if (_bundle?.Data is not null)
        {
            _ = _bundle.ReloadAsync();
        }
    }
}