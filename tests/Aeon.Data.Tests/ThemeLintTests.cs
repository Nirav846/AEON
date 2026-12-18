using System.Text.RegularExpressions;
using Xunit;

namespace Aeon.Data.Tests;

public sealed class ThemeLintTests
{
    // Allowed exception (keep small, named):
    // - Services/WorkoutPdf.cs: print-friendly PDF output is intentionally fixed black/white/grey
    //   (per task spec "leave them print-friendly; do not theme them").
    private static readonly HashSet<string> PdfException = new(StringComparer.OrdinalIgnoreCase)
    {
        Normalize("src/Aeon.App/Services/WorkoutPdf.cs"),
    };

    [Fact]
    public void XamlFiles_DoNotUseLiteralColors()
    {
        var root = FindRepoRoot();
        var xamlFiles = Directory.GetFiles(Path.Combine(root, "src", "Aeon.App"), "*.xaml", SearchOption.AllDirectories)
            .Where(p => !Normalize(p).Contains("/obj/") && !Normalize(p).Contains("/bin/"))
            .Where(p => !Normalize(p).EndsWith("Resources/Styles/Colors.xaml", StringComparison.OrdinalIgnoreCase))
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToList();

        Assert.NotEmpty(xamlFiles);

        // Literal color attributes must use a resource/binding, not hex/named colors.
        // Allowed literal value: Transparent (no contrast risk).
        var attr = new Regex(
            @"\b(?<name>TextColor|BackgroundColor|Color|Stroke|BorderColor|TabBarBackgroundColor|TabBarForegroundColor|TabBarTitleColor|TabBarUnselectedColor|TitleColor)\s*=\s*""(?<value>[^""]+)""",
            RegexOptions.Compiled);

        var violations = new List<string>();
        foreach (var file in xamlFiles)
        {
            var text = File.ReadAllText(file);
            foreach (Match m in attr.Matches(text))
            {
                var name = m.Groups["name"].Value;
                var value = m.Groups["value"].Value.Trim();
                if (value.StartsWith("{StaticResource", StringComparison.Ordinal)) continue;
                if (value.StartsWith("{DynamicResource", StringComparison.Ordinal)) continue;
                if (value.StartsWith("{AppThemeBinding", StringComparison.Ordinal)) continue;
                if (value.StartsWith("{OnAppTheme", StringComparison.Ordinal)) continue;
                if (string.Equals(value, "Transparent", StringComparison.OrdinalIgnoreCase)) continue;
                // Non-color StrokeShape etc are not captured by this attribute name list.
                var rel = Normalize(Path.GetRelativePath(root, file));
                var line = 1 + text.AsSpan(0, m.Index).Count('\n');
                violations.Add($"{rel}:{line} {name}=\"{value}\"");
            }
        }

        Assert.True(violations.Count == 0, "Literal colors in XAML (use semantic StaticResource/AppThemeBinding):\n" + string.Join("\n", violations));
    }

    [Fact]
    public void CsFiles_DoNotUseLiteralPlatformColors()
    {
        var root = FindRepoRoot();
        var csFiles = Directory.GetFiles(Path.Combine(root, "src", "Aeon.App"), "*.cs", SearchOption.AllDirectories)
            .Where(p => !Normalize(p).Contains("/obj/") && !Normalize(p).Contains("/bin/"))
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToList();

        Assert.NotEmpty(csFiles);

        var violations = new List<string>();
        foreach (var file in csFiles)
        {
            var rel = Normalize(Path.GetRelativePath(root, file));
            var text = File.ReadAllText(file);
            var lines = text.Split('\n');

            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                var lineNo = i + 1;

                // MAUI named colors like Colors.Gray/Black/White/LightGray bypass the semantic palette.
                if (Regex.IsMatch(line, @"\bColors\.[A-Za-z]") && !PdfException.Contains(rel))
                {
                    // WorkoutPdf.cs aliases Colors = FossPDF.Helpers.Colors (print-friendly PDF exception).
                    violations.Add($"{rel}:{lineNo} uses Colors.* literal");
                }

                // Hardcoded hex color construction bypasses palette.
                if (Regex.IsMatch(line, @"Color\.FromArgb\(\s*""#"))
                {
                    violations.Add($"{rel}:{lineNo} uses Color.FromArgb literal");
                }
            }
        }

        Assert.True(violations.Count == 0, "Literal platform colors in C# (resolve semantic theme resource instead):\n" + string.Join("\n", violations));
    }

    [Fact]
    public void XamlResourceReferences_ResolveToDefinedKeys()
    {
        var root = FindRepoRoot();
        var appRoot = Path.Combine(root, "src", "Aeon.App");

        var definedGlobal = LoadGlobalResourceKeys(appRoot);

        var xamlFiles = Directory.GetFiles(appRoot, "*.xaml", SearchOption.AllDirectories)
            .Where(p => !Normalize(p).Contains("/obj/") && !Normalize(p).Contains("/bin/"))
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToList();

        Assert.NotEmpty(xamlFiles);

        var refRegex = new Regex(@"\{(StaticResource|DynamicResource)\s+(?<k>[A-Za-z0-9_.]+)\}", RegexOptions.Compiled);
        var localDefRegex = new Regex(@"\bx:Key\s*=\s*""(?<k>[^""]+)""", RegexOptions.Compiled);

        var violations = new List<string>();
        foreach (var file in xamlFiles)
        {
            var text = File.ReadAllText(file);
            var local = localDefRegex.Matches(text).Select(m => m.Groups["k"].Value).ToHashSet(StringComparer.Ordinal);
            foreach (Match m in refRegex.Matches(text))
            {
                var key = m.Groups["k"].Value;
                if (definedGlobal.Contains(key) || local.Contains(key)) continue;

                var rel = Normalize(Path.GetRelativePath(root, file));
                var line = 1 + text.AsSpan(0, m.Index).Count('\n');
                violations.Add($"{rel}:{line} missing resource key '{key}'");
            }
        }

        Assert.True(violations.Count == 0,
            "Unresolved XAML resource keys (would crash at runtime):\n" + string.Join("\n", violations));
    }

    [Fact]
    public void CSharpResourceKeyReferences_ResolveToDefinedKeys()
    {
        var root = FindRepoRoot();
        var appRoot = Path.Combine(root, "src", "Aeon.App");
        var definedGlobal = LoadGlobalResourceKeys(appRoot);

        var csFiles = Directory.GetFiles(appRoot, "*.cs", SearchOption.AllDirectories)
            .Where(p => !Normalize(p).Contains("/obj/") && !Normalize(p).Contains("/bin/"))
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToList();

        var violations = new List<string>();

        // Matches: Resources["Key"], Resources.TryGetValue("Key", ...), SetDynamicResource(..., "Key")
        // Also matches ThemeBindings helper calls: BindThemeColor/BindThemeBrush(..., "LightKey", "DarkKey")
        var patterns = new[]
        {
            new Regex(@"Resources\[\s*""(?<k>[^""]+)""\s*\]", RegexOptions.Compiled),
            new Regex(@"TryGetValue\(\s*""(?<k>[^""]+)""", RegexOptions.Compiled),
            new Regex(@"SetDynamicResource\([^,]+,\s*""(?<k>[^""]+)""\)", RegexOptions.Compiled),
            new Regex(@"BindThemeColor\s*\([^,]+,\s*[^,]+,\s*""(?<k>[^""]+)""\s*,\s*""(?<k2>[^""]+)""\s*\)", RegexOptions.Compiled),
            new Regex(@"BindThemeBrush\s*\([^,]+,\s*[^,]+,\s*""(?<k>[^""]+)""\s*,\s*""(?<k2>[^""]+)""\s*\)", RegexOptions.Compiled),
        };

        foreach (var file in csFiles)
        {
            var text = File.ReadAllText(file);
            foreach (var rx in patterns)
            {
                foreach (Match m in rx.Matches(text))
                {
                    var keys = new List<string> { m.Groups["k"].Value };
                    if (m.Groups["k2"].Success) keys.Add(m.Groups["k2"].Value);
                    foreach (var key in keys)
                    {
                        if (definedGlobal.Contains(key)) continue;
                        var rel = Normalize(Path.GetRelativePath(root, file));
                        var line = 1 + text.AsSpan(0, m.Index).Count('\n');
                        violations.Add($"{rel}:{line} missing resource key '{key}'");
                    }
                }
            }
        }

        Assert.True(violations.Count == 0,
            "Unresolved C# resource key references (would crash/fail at runtime):\n" + string.Join("\n", violations));
    }

    [Fact]
    public void ColorKeys_UsedByStyles_HaveThemeAwareValues()
    {
        var root = FindRepoRoot();
        var colorsPath = Path.Combine(root, "src", "Aeon.App", "Resources", "Styles", "Colors.xaml");
        var stylesPath = Path.Combine(root, "src", "Aeon.App", "Resources", "Styles", "Styles.xaml");
        var colorsXaml = File.ReadAllText(colorsPath);
        var stylesXaml = File.ReadAllText(stylesPath);

        var defined = Regex.Matches(colorsXaml, @"x:Key=""(?<k>[^""]+)""")
            .Select(m => m.Groups["k"].Value)
            .ToHashSet(StringComparer.Ordinal);

        // Keys referenced by Styles.xaml via StaticResource.
        var referenced = Regex.Matches(stylesXaml, @"StaticResource\s+(?<k>[A-Za-z0-9_]+)")
            .Select(m => m.Groups["k"].Value)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(k => k, StringComparer.Ordinal)
            .ToList();

        var missing = referenced.Where(k => !defined.Contains(k)).ToList();
        Assert.True(missing.Count == 0, "Styles.xaml references undefined color/style keys:\n" + string.Join("\n", missing));

        // Semantic color keys must exist as a Light/Dark pair (theme-aware palette).
        var requiredSemantic = new[]
        {
            "PageBackgroundLight", "PageBackgroundDark",
            "SurfaceLight", "SurfaceDark",
            "SurfaceAltLight", "SurfaceAltDark",
            "TextPrimaryLight", "TextPrimaryDark",
            "TextSecondaryLight", "TextSecondaryDark",
            "TextOnAccentLight", "TextOnAccentDark",
            "BorderLight", "BorderDark",
            "AccentTextLight", "AccentDark",
            "Danger", "DangerDark",
        };

        var missingSemantic = requiredSemantic.Where(k => !defined.Contains(k)).ToList();
        Assert.True(missingSemantic.Count == 0, "Colors.xaml missing semantic theme keys:\n" + string.Join("\n", missingSemantic));

        // Semantic keys must be used via AppThemeBinding in XAML (not a one-sided StaticResource).
        var mustBeThemeBound = new[]
        {
            "PageBackgroundLight", "PageBackgroundDark",
            "SurfaceLight", "SurfaceDark",
            "SurfaceAltLight", "SurfaceAltDark",
            "TextPrimaryLight", "TextPrimaryDark",
            "TextSecondaryLight", "TextSecondaryDark",
            "TextOnAccentLight", "TextOnAccentDark",
            "BorderLight", "BorderDark",
            "AccentTextLight", "AccentDark",
            "DangerDark",
        };

        var appXaml = string.Join("\n", Directory
            .GetFiles(Path.Combine(root, "src", "Aeon.App"), "*.xaml", SearchOption.AllDirectories)
            .Where(p => !Normalize(p).Contains("/obj/") && !Normalize(p).Contains("/bin/"))
            .Select(File.ReadAllText));
        var themeBoundSource = stylesXaml + "\n" + appXaml;

        var notThemeBound = mustBeThemeBound
            .Where(k => !Regex.IsMatch(themeBoundSource, $@"AppThemeBinding[^>]*StaticResource\s+{Regex.Escape(k)}\b"))
            .ToList();
        Assert.True(notThemeBound.Count == 0,
            "Semantic keys must be used via AppThemeBinding in XAML:\n" + string.Join("\n", notThemeBound));
    }

    [Fact]
    public void CsFiles_DoNotUseLegacyThemeBindingApis()
    {
        var root = FindRepoRoot();
        var csFiles = Directory.GetFiles(Path.Combine(root, "src", "Aeon.App"), "*.cs", SearchOption.AllDirectories)
            .Where(p => !Normalize(p).Contains("/obj/") && !Normalize(p).Contains("/bin/"))
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToList();

        var violations = new List<string>();
        foreach (var file in csFiles)
        {
            var rel = Normalize(Path.GetRelativePath(root, file));
            var lines = File.ReadAllLines(file);
            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                var lineNo = i + 1;
                if (line.Contains("new AppThemeBinding") || line.Contains("AppThemeBinding<"))
                    violations.Add(rel + ":" + lineNo + " constructs AppThemeBinding (not public on net10; use SetAppTheme/SetAppThemeColor)");
                if (Regex.IsMatch(line, @"SetAppThemeColor\s*\([^\n]*new\s+SolidColorBrush"))
                    violations.Add(rel + ":" + lineNo + " passes SolidColorBrush to SetAppThemeColor (use SetAppTheme<Brush>)");
                if (Regex.IsMatch(line, @"\b(AccentColor|SecondaryTextColor|PrimaryTextColor)\b"))
                    violations.Add(rel + ":" + lineNo + " references removed legacy color property");
            }
        }

        Assert.True(violations.Count == 0, "Legacy/incorrect theme API usage:\n" + string.Join("\n", violations));
    }
    [Fact]
    public void ThemeHelpers_AreDefinedOnlyInThemeBindings()
    {
        var root = FindRepoRoot();
        var csFiles = Directory.GetFiles(Path.Combine(root, "src", "Aeon.App"), "*.cs", SearchOption.AllDirectories)
            .Where(p => !Normalize(p).Contains("/obj/") && !Normalize(p).Contains("/bin/"))
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToList();

        var violations = new List<string>();
        foreach (var file in csFiles)
        {
            var rel = Normalize(Path.GetRelativePath(root, file));
            var text = File.ReadAllText(file);
            bool isOwner = rel.EndsWith("src/Aeon.App/Services/ThemeBindings.cs", StringComparison.Ordinal);

            var defs = new[]
            {
                "ThemeColor(string key)",
                "BindThemeColor(BindableObject target, BindableProperty property, string lightKey, string darkKey)",
                "BindThemeBrush(BindableObject target, BindableProperty property, string lightKey, string darkKey)",
                "BindThemeImage(BindableObject target, BindableProperty property, string lightFile, string darkFile)",
            };

            foreach (var def in defs)
            {
                var hasDef = text.Contains(def, StringComparison.Ordinal);
                if (isOwner && !hasDef)
                    violations.Add(rel + " missing helper definition: " + def);
                if (!isOwner && hasDef)
                    violations.Add(rel + " defines theme helper copy: " + def);
            }
        }

        Assert.True(violations.Count == 0, "Theme helper definitions must live only in Services/ThemeBindings.cs:\n" + string.Join("\n", violations));
    }

    [Fact]
    public void ThemeBindingCalls_TargetColorTypedPropertiesOnly()
    {
        var root = FindRepoRoot();
        var csFiles = Directory.GetFiles(Path.Combine(root, "src", "Aeon.App"), "*.cs", SearchOption.AllDirectories)
            .Where(p => !Normalize(p).Contains("/obj/") && !Normalize(p).Contains("/bin/"))
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToList();

        Assert.NotEmpty(csFiles);

        var colorTypedProperties = new HashSet<string>(StringComparer.Ordinal)
        {
            "TextColorProperty", "BackgroundColorProperty", "BorderColorProperty",
            "PlaceholderColorProperty", "TitleColorProperty", "ProgressColorProperty",
            "MinimumTrackColorProperty", "MaximumTrackColorProperty", "ThumbColorProperty",
            "OnColorProperty", "ColorProperty", "RefreshColorProperty", "CancelButtonColorProperty",
            "IndicatorColorProperty", "SelectedIndicatorColorProperty",
            "BarBackgroundColorProperty", "BarTextColorProperty", "IconColorProperty",
            "UnselectedTabColorProperty", "SelectedTabColorProperty",
            "ForegroundColorProperty", "DisabledColorProperty", "UnselectedColorProperty",
            "TabBarBackgroundColorProperty", "TabBarForegroundColorProperty", "TabBarTitleColorProperty", "TabBarUnselectedColorProperty",
        };

        var brushTypedProperties = new HashSet<string>(StringComparer.Ordinal)
        {
            "StrokeProperty", "BackgroundProperty", "FillProperty", "BrushProperty",
        };

        var violations = new List<string>();
        // Match BindThemeColor(target, PropertyName, ...) calls - skip method definition lines (those contain "=>" or "private static")
        var bindThemeColorRegex = new Regex(@"BindThemeColor\s*\(\s*[^,]+,\s*(?<prop>\w+)\s*,", RegexOptions.Compiled);
        // Match SetAppThemeColor(PropertyName, ...) calls - skip method definition lines
        var setAppThemeColorRegex = new Regex(@"SetAppThemeColor\s*\(\s*(?<prop>\w+)\s*,", RegexOptions.Compiled);

        foreach (var file in csFiles)
        {
            var rel = Normalize(Path.GetRelativePath(root, file));
            var text = File.ReadAllText(file);
            var lines = text.Split('\n');

            // Check BindThemeColor calls
            foreach (Match m in bindThemeColorRegex.Matches(text))
            {
                var lineNo = 1 + text.AsSpan(0, m.Index).Count('\n');
                var line = lines[lineNo - 1];
                // Skip helper method definitions (ThemeBindings.cs) and any method signature.
                if (line.Contains("=>") || line.Contains("private static") || line.Contains("internal static")) continue;

                var prop = m.Groups["prop"].Value;
                if (prop == "property") continue; // method parameter name
                if (brushTypedProperties.Contains(prop))
                {
                    violations.Add(rel + ":" + lineNo + " uses BindThemeColor with Brush-typed property " + prop + " -- use BindThemeBrush for Brush properties");
                }
                else if (!colorTypedProperties.Contains(prop))
                {
                    violations.Add(rel + ":" + lineNo + " uses BindThemeColor with unknown property " + prop + " -- add to allow-list if Color-typed");
                }
            }

            // Check direct SetAppThemeColor calls
            foreach (Match m in setAppThemeColorRegex.Matches(text))
            {
                var lineNo = 1 + text.AsSpan(0, m.Index).Count('\n');
                var line = lines[lineNo - 1];
                if (line.Contains("=>") || line.Contains("private static") || line.Contains("internal static")) continue;

                var prop = m.Groups["prop"].Value;
                if (prop == "property") continue; // method parameter name
                if (brushTypedProperties.Contains(prop))
                {
                    violations.Add(rel + ":" + lineNo + " uses SetAppThemeColor with Brush-typed property " + prop + " -- use BindThemeBrush for Brush properties");
                }
                else if (!colorTypedProperties.Contains(prop))
                {
                    violations.Add(rel + ":" + lineNo + " uses SetAppThemeColor with unknown property " + prop + " -- add to allow-list if Color-typed");
                }
            }
        }

        Assert.True(violations.Count == 0, "Theme binding property type violations:\n" + string.Join("\n", violations));
    }

    [Fact]
    public void ThemeImageBindingCalls_TargetToolbarIconsOnly()
    {
        var root = FindRepoRoot();
        var csFiles = Directory.GetFiles(Path.Combine(root, "src", "Aeon.App"), "*.cs", SearchOption.AllDirectories)
            .Where(p => !Normalize(p).Contains("/obj/") && !Normalize(p).Contains("/bin/"))
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToList();

        Assert.NotEmpty(csFiles);

        // Images have no theme-aware Color/Brush equivalent, so BindThemeImage is
        // allow-listed only for image-source properties on toolbar items and shell tabs.
        // Anything else is a mistake, not an extension point.
        var allowedProperties = new HashSet<string>(StringComparer.Ordinal)
        {
            "ToolbarItem.IconImageSourceProperty",
            "Tab.IconImageSourceProperty",
        };

        var violations = new List<string>();
        var bindThemeImageRegex = new Regex(@"BindThemeImage\s*\(\s*[^,]+,\s*(?<prop>[A-Za-z_][\w.]*)\s*,", RegexOptions.Compiled);

        foreach (var file in csFiles)
        {
            var rel = Normalize(Path.GetRelativePath(root, file));
            var text = File.ReadAllText(file);
            var lines = text.Split('\n');

            foreach (Match m in bindThemeImageRegex.Matches(text))
            {
                var lineNo = 1 + text.AsSpan(0, m.Index).Count('\n');
                var line = lines[lineNo - 1];
                if (line.Contains("=>") || line.Contains("static")) continue;

                var prop = m.Groups["prop"].Value;
                if (!allowedProperties.Contains(prop))
                {
                    violations.Add(rel + ":" + lineNo + " uses BindThemeImage with property " + prop
                        + " -- only ToolbarItem.IconImageSourceProperty is allowed");
                }
            }
        }

        Assert.True(violations.Count == 0, "Theme image binding property violations:\n" + string.Join("\n", violations));
    }

    [Fact]
    public void ShellTabIcons_HaveLightDarkPairAndAreThemeBound()
    {
        var root = FindRepoRoot();
        var shellPath = Path.Combine(root, "src", "Aeon.App", "AppShell.xaml");
        var codePath = Path.Combine(root, "src", "Aeon.App", "AppShell.xaml.cs");
        var imagesDir = Path.Combine(root, "src", "Aeon.App", "Resources", "Images");
        var shell = File.ReadAllText(shellPath);
        var code = File.ReadAllText(codePath);

        var tabIconRegex = new Regex(@"IconImageSource\s*=\s*""(?<file>[^""]+)""", RegexOptions.Compiled);
        var icons = tabIconRegex.Matches(shell).Select(m => m.Groups["file"].Value).ToList();
        Assert.NotEmpty(icons);

        var violations = new List<string>();
        foreach (var light in icons)
        {
            if (!light.EndsWith("_light.png", StringComparison.Ordinal))
            {
                violations.Add("tab icon '" + light + "' must be a *_light.png resource");
                continue;
            }
            var dark = light.Replace("_light.png", "_dark.png", StringComparison.Ordinal);
            // MAUI stores SVG sources in Resources/Images and serves them by .png name.
            var darkSource = Path.ChangeExtension(dark, ".svg");
            if (!File.Exists(Path.Combine(imagesDir, darkSource)))
            {
                violations.Add("missing dark tab icon source '" + darkSource + "'");
            }
            if (!code.Contains("\"" + light + "\"", StringComparison.Ordinal) ||
                !code.Contains("\"" + dark + "\"", StringComparison.Ordinal))
            {
                violations.Add("tab icon pair '" + light + "' / '" + dark + "' is not theme-bound in AppShell.xaml.cs");
            }
        }
        if (icons.Count > 0 && !code.Contains("Tab.IconImageSourceProperty", StringComparison.Ordinal))
        {
            violations.Add("AppShell.xaml.cs must bind Tab.IconImageSourceProperty");
        }

        Assert.True(violations.Count == 0, "Shell tab icon theme violations:\n" + string.Join("\n", violations));
    }

    private static HashSet<string> LoadGlobalResourceKeys(string appRoot)
    {
        // Global resource dictionaries merged by App.xaml.
        var files = new[]
        {
            Path.Combine(appRoot, "Resources", "Styles", "Colors.xaml"),
            Path.Combine(appRoot, "Resources", "Styles", "Styles.xaml"),
            Path.Combine(appRoot, "App.xaml"),
        };

        var keys = new HashSet<string>(StringComparer.Ordinal);
        var keyRx = new Regex(@"\bx:Key\s*=\s*""(?<k>[^""]+)""", RegexOptions.Compiled);
        foreach (var file in files)
        {
            if (!File.Exists(file)) continue;
            var text = File.ReadAllText(file);
            foreach (Match m in keyRx.Matches(text))
            {
                keys.Add(m.Groups["k"].Value);
            }
        }

        // Implicit styles (TargetType, no x:Key) are valid resources but are not referenced by key;
        // we only validate explicit key references.
        return keys;
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 10 && dir is not null; i++)
        {
            if (File.Exists(Path.Combine(dir.FullName, "AGENTS.md")) && Directory.Exists(Path.Combine(dir.FullName, "src")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("Could not locate repo root (AGENTS.md + src/) from test base directory.");
    }

    private static string Normalize(string path) => path.Replace('\\', '/');
}