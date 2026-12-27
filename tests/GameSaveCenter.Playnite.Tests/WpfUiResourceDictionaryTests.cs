using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Controls.Primitives;
using System.Xml.Linq;
using GameSaveCenter.Playnite;
using GameSaveCenter.Playnite.Settings;
using GameSaveCenter.Playnite.Views;
using GameSaveCenter.Playnite.Controls;
using GameSaveCenter.Playnite.Infrastructure;
using WpfPath = System.Windows.Shapes.Path;
using WpfShape = System.Windows.Shapes.Shape;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

public sealed class WpfUiResourceDictionaryTests
{
    [Fact]
    public void FollowPlayniteUsesTheActiveThemeModeWhenBothThemeBrushSetsArePublished()
    {
        Exception? exception = null;

        var thread = new Thread(() =>
        {
            try
            {
                var host = new Border();
                host.Resources["WindowBackgroundBrush"] = new SolidColorBrush(Color.FromRgb(235, 235, 235));
                host.Resources["DarkWindowBackgroundBrush"] = new SolidColorBrush(Color.FromRgb(20, 20, 20));
                // This is the stale Playnite Default resource that previously won because its
                // key was checked before the active theme's correctly spelled key.
                host.Resources["WindowBackgourndBrush"] = new SolidColorBrush(Color.FromRgb(17, 19, 25));
                host.Resources["TextBrush"] = new SolidColorBrush(Colors.Black);
                host.Resources["TextBrushDark"] = new SolidColorBrush(Colors.White);
                host.Resources["ThemeDarkStyle"] = false;

                var factoryType = typeof(DashboardView).Assembly.GetType(
                    "GameSaveCenter.Playnite.Infrastructure.AdaptiveThemePaletteFactory",
                    throwOnError: true)!;
                var create = factoryType.GetMethod("Create", BindingFlags.Public | BindingFlags.Static)!;

                var lightPalette = create.Invoke(
                    null,
                    new object[] { host, true, 78, GameSaveCenterThemeMode.FollowPlaynite })!;
                Assert.False((bool)lightPalette.GetType().GetProperty("IsDark")!.GetValue(lightPalette)!);
                Assert.Equal(Colors.Black, (Color)lightPalette.GetType().GetProperty("PrimaryText")!.GetValue(lightPalette)!);

                host.Resources["ThemeDarkStyle"] = true;
                var darkPalette = create.Invoke(
                    null,
                    new object[] { host, true, 78, GameSaveCenterThemeMode.FollowPlaynite })!;
                Assert.True((bool)darkPalette.GetType().GetProperty("IsDark")!.GetValue(darkPalette)!);
                Assert.Equal(Colors.White, (Color)darkPalette.GetType().GetProperty("PrimaryText")!.GetValue(darkPalette)!);
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
    }

    [Fact]
    public void FollowPlaynitePrefersTheDisplayingWindowOverAChildFallbackResource()
    {
        Exception? exception = null;
        var followsWindowTheme = false;

        var thread = new Thread(() =>
        {
            Window? window = null;
            try
            {
                var page = new Border();
                page.Resources["WindowBackgroundBrush"] = new SolidColorBrush(Color.FromRgb(20, 20, 20));
                page.Resources["TextBrush"] = new SolidColorBrush(Colors.White);
                page.Resources["TextBrushDark"] = new SolidColorBrush(Colors.Black);
                page.Resources["ThemeDarkStyle"] = true;

                window = new Window
                {
                    Width = 240,
                    Height = 160,
                    WindowStyle = WindowStyle.None,
                    ShowInTaskbar = false,
                    ShowActivated = false,
                    Opacity = 0.01,
                    Content = page
                };
                window.Resources["WindowBackgroundBrush"] = new SolidColorBrush(Color.FromRgb(248, 249, 252));
                window.Resources["DarkWindowBackgroundBrush"] = new SolidColorBrush(Color.FromRgb(22, 23, 30));
                window.Resources["TextBrush"] = new SolidColorBrush(Colors.Black);
                window.Resources["TextBrushDark"] = new SolidColorBrush(Colors.White);
                window.Resources["ThemeDarkStyle"] = false;
                window.Show();
                window.UpdateLayout();

                var factoryType = typeof(DashboardView).Assembly.GetType(
                    "GameSaveCenter.Playnite.Infrastructure.AdaptiveThemePaletteFactory",
                    throwOnError: true)!;
                var palette = factoryType.GetMethod("Create", BindingFlags.Public | BindingFlags.Static)!.Invoke(
                    null,
                    new object[] { page, true, 78, GameSaveCenterThemeMode.FollowPlaynite })!;
                followsWindowTheme = !(bool)palette.GetType().GetProperty("IsDark")!.GetValue(palette)!;
            }
            catch (Exception caught)
            {
                exception = caught;
            }
            finally
            {
                window?.Close();
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
        Assert.True(followsWindowTheme);
    }

    [Fact]
    public void FloatingThemeResourcesStayLocalToDashboardAndSettingsOwners()
    {
        Exception? exception = null;
        var dashboardPopup = Colors.Transparent;
        var settingsPopup = Colors.Transparent;
        var dashboardShell = Colors.Transparent;
        var settingsShell = Colors.Transparent;

        var thread = new Thread(() =>
        {
            try
            {
                var dashboardOwner = new Border();
                var settingsOwner = new Border();
                var factoryType = typeof(DashboardView).Assembly.GetType(
                    "GameSaveCenter.Playnite.Infrastructure.AdaptiveThemePaletteFactory",
                    throwOnError: true)!;
                var create = factoryType.GetMethod("Create", BindingFlags.Public | BindingFlags.Static)!;
                var applyRuntime = factoryType.GetMethod("ApplyRuntimeThemeResources", BindingFlags.Public | BindingFlags.Static)!;

                var dashboardPalette = create.Invoke(
                    null,
                    new object[] { dashboardOwner, true, 78, GameSaveCenterThemeMode.Light })!;
                var settingsPalette = create.Invoke(
                    null,
                    new object[] { settingsOwner, true, 78, GameSaveCenterThemeMode.Dark })!;
                var dashboardResources = new ResourceDictionary();
                var settingsResources = new ResourceDictionary();

                applyRuntime.Invoke(null, new object[] { dashboardResources, dashboardPalette, true, true });
                applyRuntime.Invoke(null, new object[] { settingsResources, settingsPalette, true, true });

                dashboardPopup = Assert.IsType<SolidColorBrush>(dashboardResources["GscPopupBrush"]).Color;
                settingsPopup = Assert.IsType<SolidColorBrush>(settingsResources["GscPopupBrush"]).Color;
                dashboardShell = ReadFirstBrushColor(dashboardResources["GscGlassStrongBrush"] as Brush);
                settingsShell = ReadFirstBrushColor(settingsResources["GscGlassStrongBrush"] as Brush);

                Assert.Null(dashboardOwner.Resources["GscPopupBrush"]);
                Assert.Null(settingsOwner.Resources["GscPopupBrush"]);
                Assert.Null(dashboardResources["GscSettingsShellBrush"]);
                Assert.Null(settingsResources["GscSettingsShellBrush"]);
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
        Assert.NotEqual(dashboardPopup, settingsPopup);
        Assert.NotEqual(dashboardShell, settingsShell);
    }

    private static Color ReadFirstBrushColor(Brush? brush)
        => brush switch
        {
            SolidColorBrush solid => solid.Color,
            GradientBrush gradient when gradient.GradientStops.Count > 0 => gradient.GradientStops[0].Color,
            _ => throw new InvalidOperationException("A theme surface must resolve to a readable brush.")
        };

    [Fact]
    public void ProductionNavigationCentersEachIconAndLabelOnTheSameRow()
    {
        var root = FindRepositoryRoot();
        var shell = File.ReadAllText(Path.Combine(root, "src", "GameSaveCenter.Playnite", "Views", "AcrylicProductionShellView.xaml"));
        var resources = File.ReadAllText(Path.Combine(root, "src", "GameSaveCenter.Playnite", "Themes", "AcrylicProductionResources.xaml"));

        Assert.Contains("<Setter Property=\"VerticalContentAlignment\" Value=\"Center\"/>", resources);
        var navigation = XDocument.Parse(shell);
        var xaml = XNamespace.Get("http://schemas.microsoft.com/winfx/2006/xaml");
        foreach (var (name, icon) in new[]
        {
            ("Overview", "Home"), ("Saves", "Saves"), ("Trainers", "Mods"), ("Media", "Media"),
            ("Tasks", "Tasks"), ("Notifications", "Notifications"), ("Maintenance", "Maintenance"), ("Settings", "Settings")
        })
        {
            Assert.Contains($"x:Name=\"Nav{name}Content\" Orientation=\"Horizontal\" VerticalAlignment=\"Center\"", shell);
            Assert.Contains($"x:Name=\"Nav{name}Label\"", shell);
            var content = navigation.Descendants().Single(element => (string?)element.Attribute(xaml + "Name") == $"Nav{name}Content");
            Assert.Single(content.Elements().Where(element =>
                (string?)element.Attribute("IconData") == $"{{StaticResource GscIconNav{icon}}}"));
            Assert.Single(content.Elements().Where(element =>
                (string?)element.Attribute(xaml + "Name") == $"Nav{name}Label"));
        }
    }

    [Fact]
    public void ThemeAwareIconPackUsesSharedGeometryAndInheritableForeground()
    {
        var root = FindRepositoryRoot();
        var iconPack = File.ReadAllText(Path.Combine(root, "src", "GameSaveCenter.Playnite", "Themes", "GscIconPack.xaml"));
        var iconControl = File.ReadAllText(Path.Combine(root, "src", "GameSaveCenter.Playnite", "Controls", "ThemeAwareIcon.cs"));

        foreach (var key in new[]
        {
            "GscIconNavHome", "GscIconNavSaves", "GscIconNavMods", "GscIconNavMedia",
            "GscIconNavTasks", "GscIconNavMaintenance", "GscIconNavSettings",
            "GscIconActionBackup", "GscIconActionBrowseFolder", "GscIconActionHistory",
            "GscIconActionRefresh", "GscIconActionRestore", "GscIconActionRun",
            "GscIconActionUpload", "GscIconActionVerify", "GscIconActionCategorize", "GscIconActionIgnore",
            "GscIconSectionAppearance", "GscIconSectionAutomation", "GscIconSectionBackupRestore",
            "GscIconSectionGeneralDirectory", "GscIconSectionMigration", "GscIconStatusError", "GscIconStatusInfo",
            "GscIconStatusSuccess", "GscIconStatusWarning"
        })
        {
            Assert.Contains($"x:Key=\"{key}\"", iconPack);
        }

        Assert.Contains("IconDataProperty", iconControl);
        Assert.Contains("Foreground}", iconPack);
        Assert.Contains("Fill=\"Transparent\"", iconPack);
        Assert.DoesNotContain("Segoe MDL2 Assets", iconPack);
    }

    [Fact]
    public void SharedGlassButtonAliasesKeepThemeStatesAndPressFeedback()
    {
        var root = FindRepositoryRoot();
        var buttonStyles = File.ReadAllText(Path.Combine(root, "src", "GameSaveCenter.Playnite", "Themes", "ButtonStyles.xaml"));
        var production = File.ReadAllText(Path.Combine(root, "src", "GameSaveCenter.Playnite", "Themes", "WpfUiProduction.xaml"));
        var redesign = File.ReadAllText(Path.Combine(root, "src", "GameSaveCenter.Playnite", "Themes", "Redesign.xaml"));

        Assert.Contains("x:Key=\"GlassButton\"", buttonStyles);
        Assert.Contains("x:Key=\"PrimaryGlassButton\"", buttonStyles);
        Assert.Contains("x:Key=\"DangerGlassButton\"", buttonStyles);
        Assert.Contains("x:Key=\"IconButton\"", buttonStyles);
        Assert.Contains("x:Key=\"SegmentedButton\"", buttonStyles);
        Assert.Contains("x:Key=\"GscSecondaryButton\"", buttonStyles);
        Assert.Contains("x:Key=\"GscDangerButton\"", buttonStyles);
        Assert.Contains("x:Key=\"GscIconButton\"", buttonStyles);
        Assert.Contains("Appearance\" Value=\"Danger\"", production);
        Assert.Contains("Storyboard.TargetName=\"PressedOverlay\" Storyboard.TargetProperty=\"Opacity\"", production);
        Assert.DoesNotContain("RenderTransform.(ScaleTransform.ScaleX)", production);
        Assert.DoesNotContain("RenderTransform.(ScaleTransform.ScaleY)", production);
        Assert.Contains("Themes/ButtonStyles.xaml", redesign);
        Assert.DoesNotContain("BlurEffect", buttonStyles);
    }

    [Fact]
    public void ExistingButtonsUseGlassSurfaceAndSidebarIconUsesPlayniteGlyphBrush()
    {
        var root = FindRepositoryRoot();
        var production = File.ReadAllText(Path.Combine(root, "src", "GameSaveCenter.Playnite", "Themes", "WpfUiProduction.xaml"));
        var buttonStyles = File.ReadAllText(Path.Combine(root, "src", "GameSaveCenter.Playnite", "Themes", "ButtonStyles.xaml"));
        var plugin = File.ReadAllText(Path.Combine(root, "src", "GameSaveCenter.Playnite", "GameSaveCenterPlugin.cs"));

        Assert.Contains("Value=\"{DynamicResource GscGlassFillBrush}\"", production);
        Assert.Contains("Value=\"{DynamicResource GscGlassStrokeBrush}\"", production);
        Assert.Contains("Value=\"{DynamicResource GscButtonGlassBrush}\"", production);
        Assert.Contains("Value=\"{DynamicResource GscButtonGlassBorderBrush}\"", production);
        Assert.Contains("x:Key=\"GlassButton\"", buttonStyles);
        Assert.Contains("Background\" Value=\"{DynamicResource GscButtonGlassBrush}\"", buttonStyles);
        Assert.Contains("BorderBrush\" Value=\"{DynamicResource GscButtonGlassBorderBrush}\"", buttonStyles);
        Assert.Contains("Icon = CreateThemeAwareSidebarIcon()", plugin);
        Assert.Contains("GlyphBrush", plugin);

        Exception? exception = null;
        WpfPath? icon = null;
        double iconWidth = 0;
        double iconHeight = 0;
        bool hasThemeStrokeReference = false;
        var thread = new Thread(() =>
        {
            try
            {
                icon = GameSaveCenterPlugin.CreateThemeAwareSidebarIcon();
                iconWidth = icon.Width;
                iconHeight = icon.Height;
                hasThemeStrokeReference = icon.ReadLocalValue(WpfShape.StrokeProperty) != DependencyProperty.UnsetValue;
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
        Assert.NotNull(icon);
        Assert.Equal(24, iconWidth);
        Assert.Equal(24, iconHeight);
        Assert.True(hasThemeStrokeReference);
        Assert.True(File.Exists(Path.Combine(root, "src", "GameSaveCenter.Playnite", "icon.png")));
    }

    [Fact]
    public void LocalAccentTokensFollowTheHostPaletteWithoutStaticThemeCapture()
    {
        Exception? exception = null;

        var thread = new Thread(() =>
        {
            try
            {
                var host = new System.Windows.Controls.Border();
                var hostAccent = Color.FromRgb(84, 61, 190);
                // Simulate the plugin's initial dark fallback on the visual itself while the
                // Playnite theme publishes a light window resource above it.
                host.Background = new SolidColorBrush(Color.FromRgb(17, 19, 25));
                // This is Playnite Desktop's actual built-in resource key (including its
                // historical spelling). Settings dialogs may not inherit the main window's
                // Background property, so FollowPlaynite must read this resource directly.
                host.Resources["WindowBackgourndBrush"] = new SolidColorBrush(Color.FromRgb(248, 249, 252));
                host.Resources["TextBrush"] = new SolidColorBrush(Colors.Black);
                host.Resources["TextBrushDark"] = new SolidColorBrush(Colors.White);
                host.Resources["HighlightGlyphBrush"] = new SolidColorBrush(hostAccent);

                var factoryType = typeof(DashboardView).Assembly.GetType(
                    "GameSaveCenter.Playnite.Infrastructure.AdaptiveThemePaletteFactory",
                    throwOnError: true)!;
                var palette = factoryType.GetMethod("Create", BindingFlags.Public | BindingFlags.Static)!.Invoke(
                    null,
                    new object[] { host, true, 78, GameSaveCenterThemeMode.FollowPlaynite })!;

                Assert.False((bool)palette.GetType().GetProperty("IsDark")!.GetValue(palette)!);
                Assert.True((bool)palette.GetType().GetProperty("GlassEnabled")!.GetValue(palette)!);
                Assert.Equal(Colors.Black, (Color)palette.GetType().GetProperty("PrimaryText")!.GetValue(palette)!);
                Assert.Equal(hostAccent, (Color)palette.GetType().GetProperty("Accent")!.GetValue(palette)!);
                Assert.Equal(Colors.White, (Color)palette.GetType().GetProperty("OnAccentText")!.GetValue(palette)!);

                var localResources = new ResourceDictionary();
                factoryType.GetMethod("ApplyAccentResources", BindingFlags.Public | BindingFlags.Static)!.Invoke(
                    null,
                    new object[] { localResources, palette });
                Assert.Equal(hostAccent, Assert.IsType<SolidColorBrush>(localResources["AccentBrush"]).Color);
                Assert.Equal(hostAccent, Assert.IsType<Color>(localResources["AccentBrushColor"]));
                Assert.IsType<SolidColorBrush>(localResources["AccentTintBrush"]);
                Assert.IsType<SolidColorBrush>(localResources["AccentTintStrongBrush"]);
                Assert.IsType<SolidColorBrush>(localResources["AccentStrokeBrush"]);
                Assert.IsType<SolidColorBrush>(localResources["TextOnAccentBrush"]);
                Assert.IsType<SolidColorBrush>(localResources["GscErrorTintBrush"]);
                Assert.IsType<SolidColorBrush>(localResources["GscRestoreInfoFillBrush"]);
                Assert.IsType<SolidColorBrush>(localResources["GscRestoreInfoStrokeBrush"]);
                Assert.IsType<SolidColorBrush>(localResources["GscSafetyFillBrush"]);
                Assert.IsType<SolidColorBrush>(localResources["GscSafetyStrokeBrush"]);
                Assert.IsType<SolidColorBrush>(localResources["GscMutedStatusBrush"]);
                var buttonGlass = Assert.IsType<LinearGradientBrush>(localResources["GscButtonGlassBrush"]);
                Assert.All(buttonGlass.GradientStops, stop => Assert.InRange(stop.Color.A, (byte)1, (byte)254));
                Assert.All(buttonGlass.GradientStops, stop => Assert.InRange(stop.Color.A, (byte)1, (byte)170));
                var primaryButton = Assert.IsType<LinearGradientBrush>(localResources["GscPrimaryButtonBrush"]);
                // Text-bearing CTA chrome must not expose a glass alpha stop: an artwork or
                // shell backdrop otherwise changes the effective OnAccent contrast at the
                // gradient midpoint. The brush remains a gradient resource for state/template
                // compatibility, but every stop is intentionally opaque.
                Assert.All(primaryButton.GradientStops, stop => Assert.Equal(255, stop.Color.A));
                Assert.IsType<SolidColorBrush>(localResources["GscButtonGlassBorderBrush"]);
                var strongerPalette = factoryType.GetMethod("Create", BindingFlags.Public | BindingFlags.Static)!.Invoke(
                    null,
                    new object[] { host, true, 100, GameSaveCenterThemeMode.FollowPlaynite })!;
                var strongerResources = new ResourceDictionary();
                factoryType.GetMethod("ApplyAccentResources", BindingFlags.Public | BindingFlags.Static)!.Invoke(
                    null,
                    new object[] { strongerResources, strongerPalette });
                factoryType.GetMethod("ApplyWpfUiResources", BindingFlags.Public | BindingFlags.Static)!.Invoke(
                    null,
                    new object[] { localResources, palette });
                var buttonGlassBorder = Assert.IsType<SolidColorBrush>(localResources["GscButtonGlassBorderBrush"]);
                Assert.Equal((byte)31, buttonGlassBorder.Color.A);
                var wpfUiAccent = Assert.IsType<SolidColorBrush>(localResources["AccentFillColorDefaultBrush"]);
                var wpfUiText = Assert.IsType<SolidColorBrush>(localResources["TextOnAccentFillColorPrimaryBrush"]);
                Assert.Equal(hostAccent, wpfUiAccent.Color);
                Assert.Equal(Colors.White, wpfUiText.Color);

                var materialResources = factoryType.GetMethod("ApplyMaterialResources", BindingFlags.Public | BindingFlags.Static)!;
                materialResources.Invoke(null, new object[] { localResources, palette, false, false });
                Assert.Null(localResources["GscSurfaceEffect"]);
                Assert.Null(localResources["GscPrimaryButtonEffect"]);
                Assert.Null(localResources["GscSidebarEffect"]);
                var disabledWideWash = Assert.IsType<LinearGradientBrush>(localResources["GscAmbientWideWashBrush"]);
                Assert.All(disabledWideWash.GradientStops, stop => Assert.Equal(0, stop.Color.A));
                Assert.Equal(0d, Assert.IsType<double>(localResources["GscGameBackgroundOpacity"]));
                Assert.Equal(0, Assert.IsType<SolidColorBrush>(localResources["GscGameBackgroundTintBrush"]).Color.A);
                Assert.Null(localResources["GscGameBackgroundEffect"]);
                Assert.Null(localResources["GscPopupEffect"]);
                Assert.Null(localResources["GscDialogEffect"]);
                Assert.Null(localResources["GscSliderThumbEffect"]);
                Assert.False(Assert.IsType<bool>(localResources["GscPopupAllowsTransparency"]));
                Assert.Equal(PopupAnimation.None, Assert.IsType<PopupAnimation>(localResources["GscPopupAnimation"]));

                materialResources.Invoke(null, new object[] { localResources, palette, true, true });
                var mediumAmbientOpacity = Assert.IsType<double>(localResources["GscAmbientPageOpacity"]);
                Assert.Equal(0d, mediumAmbientOpacity);
                var strongerMaterialResources = new ResourceDictionary();
                materialResources.Invoke(null, new object[] { strongerMaterialResources, strongerPalette, true, false });
                Assert.Equal(0d, Assert.IsType<double>(strongerMaterialResources["GscAmbientPageOpacity"]));
                Assert.IsType<DropShadowEffect>(localResources["GscSurfaceEffect"]);
                var primaryButtonEffect = Assert.IsType<DropShadowEffect>(localResources["GscPrimaryButtonEffect"]);
                Assert.Equal(18d, primaryButtonEffect.BlurRadius);
                Assert.Equal(0d, primaryButtonEffect.ShadowDepth);
                Assert.Equal(0.40d, primaryButtonEffect.Opacity, 3);
                Assert.IsType<DropShadowEffect>(localResources["GscSidebarEffect"]);
                var wideWash = Assert.IsType<LinearGradientBrush>(localResources["GscAmbientWideWashBrush"]);
                Assert.Equal(new Point(0, 0), wideWash.StartPoint);
                Assert.Equal(new Point(1, 1), wideWash.EndPoint);
                Assert.True(wideWash.GradientStops.Count >= 6);
                Assert.Contains(wideWash.GradientStops, stop => stop.Color.A > 0);
                Assert.True(Assert.IsType<double>(localResources["GscGameBackgroundOpacity"]) > 0);
                Assert.True(Assert.IsType<SolidColorBrush>(localResources["GscGameBackgroundTintBrush"]).Color.A > 0);
                var gameBackgroundBlur = Assert.IsType<BlurEffect>(localResources["GscGameBackgroundEffect"]);
                var lowStrengthPalette = factoryType.GetMethod("Create", BindingFlags.Public | BindingFlags.Static)!.Invoke(
                    null,
                    new object[] { host, true, 20, GameSaveCenterThemeMode.FollowPlaynite })!;
                var lowStrengthResources = new ResourceDictionary();
                materialResources.Invoke(null, new object[] { lowStrengthResources, lowStrengthPalette, true, false });
                var lowStrengthBlur = Assert.IsType<BlurEffect>(lowStrengthResources["GscGameBackgroundEffect"]);
                Assert.Equal(20d, lowStrengthBlur.Radius, 3);
                Assert.Equal(78d, gameBackgroundBlur.Radius, 3);
                Assert.Equal(RenderingBias.Performance, gameBackgroundBlur.RenderingBias);
                var strongerGameBackgroundBlur = Assert.IsType<BlurEffect>(strongerMaterialResources["GscGameBackgroundEffect"]);
                Assert.Equal(100d, strongerGameBackgroundBlur.Radius, 3);
                Assert.Equal(58d, gameBackgroundBlur.Radius - lowStrengthBlur.Radius, 3);
                Assert.Equal(22d, strongerGameBackgroundBlur.Radius - gameBackgroundBlur.Radius, 3);
                var strongerWideWash = Assert.IsType<LinearGradientBrush>(strongerMaterialResources["GscAmbientWideWashBrush"]);
                Assert.True(
                    strongerWideWash.GradientStops.Max(stop => stop.Color.A)
                    > wideWash.GradientStops.Max(stop => stop.Color.A));
                Assert.IsType<DropShadowEffect>(localResources["GscPopupEffect"]);
                Assert.IsType<DropShadowEffect>(localResources["GscDialogEffect"]);
                Assert.IsType<DropShadowEffect>(localResources["GscSliderThumbEffect"]);
                Assert.True(Assert.IsType<bool>(localResources["GscPopupAllowsTransparency"]));
                Assert.Equal(PopupAnimation.Fade, Assert.IsType<PopupAnimation>(localResources["GscPopupAnimation"]));

                var runtimeResources = new ResourceDictionary();
                var createControlledPalette = factoryType.GetMethod("CreateWithHighContrastOverride", BindingFlags.Public | BindingFlags.Static)!;
                var applyRuntimeTheme = factoryType.GetMethod("ApplyRuntimeThemeResources", BindingFlags.Public | BindingFlags.Static)!;
                var normalRuntimePalette = createControlledPalette.Invoke(
                    null,
                    new object[] { host, true, 78, GameSaveCenterThemeMode.FollowPlaynite, false })!;
                var highContrastRuntimePalette = createControlledPalette.Invoke(
                    null,
                    new object[] { host, true, 78, GameSaveCenterThemeMode.FollowPlaynite, true })!;

                applyRuntimeTheme.Invoke(null, new[] { runtimeResources, normalRuntimePalette, true, true });
                Assert.Equal(PopupAnimation.Fade, Assert.IsType<PopupAnimation>(runtimeResources["GscPopupAnimation"]));
                applyRuntimeTheme.Invoke(null, new[] { runtimeResources, normalRuntimePalette, true, false });
                Assert.Equal(PopupAnimation.None, Assert.IsType<PopupAnimation>(runtimeResources["GscPopupAnimation"]));
                applyRuntimeTheme.Invoke(null, new[] { runtimeResources, highContrastRuntimePalette, true, true });
                Assert.Equal(PopupAnimation.None, Assert.IsType<PopupAnimation>(runtimeResources["GscPopupAnimation"]));
                applyRuntimeTheme.Invoke(null, new[] { runtimeResources, normalRuntimePalette, true, true });
                Assert.Equal(PopupAnimation.Fade, Assert.IsType<PopupAnimation>(runtimeResources["GscPopupAnimation"]));

                var gameGlass = factoryType.GetMethod("ApplyGameBackgroundGlassResources", BindingFlags.Public | BindingFlags.Static)!;
                var ambientBrush = new LinearGradientBrush
                {
                    StartPoint = new Point(0, 0),
                    EndPoint = new Point(1, 1)
                };
                ambientBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0x40, 0xD8, 0x6A, 0x5C), 0));
                ambientBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0x38, 0x4E, 0xA8, 0xD8), 1));
                ambientBrush.Freeze();
                gameGlass.Invoke(null, new object[] { localResources, palette, ambientBrush, true, true });
                var adaptiveGlass = Assert.IsType<LinearGradientBrush>(localResources["GscGlassStrongBrush"]);
                Assert.True(adaptiveGlass.GradientStops.Count >= 2);
                Assert.All(adaptiveGlass.GradientStops, stop => Assert.InRange(stop.Color.A, 1, 254));
                Assert.True(adaptiveGlass.GradientStops.Select(stop => stop.Color).Distinct().Count() > 1);
                Assert.Same(localResources["GscGlassStrongBrush"], localResources["CardBackgroundFillColorDefaultBrush"]);

                gameGlass.Invoke(null, new object[] { localResources, palette, null!, false, false });
                Assert.IsType<SolidColorBrush>(localResources["GscGlassStrongBrush"]);

                Assert.IsType<SolidColorBrush>(localResources["GscGlassStrongBrush"]);
                Assert.IsAssignableFrom<Brush>(localResources["GscSidebarBrush"]);
                Assert.IsAssignableFrom<Brush>(localResources["GscGlassFillBrush"]);
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);

        var repositoryRoot = FindRepositoryRoot();
        var dashboardCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml.cs"));
        var settingsCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Settings", "GameSaveCenterSettingsView.xaml.cs"));
        Assert.Contains("AdaptiveThemePaletteFactory.ApplyRuntimeThemeResources(Resources, palette", dashboardCode);
        Assert.Contains("AdaptiveThemePaletteFactory.ApplyRuntimeThemeResources(ProductionShellView.Resources, palette", dashboardCode);
        Assert.Contains("foreach (var workspaceView in ProductionShellView.WorkspaceViews)", dashboardCode);
        Assert.Contains("AdaptiveThemePaletteFactory.ApplyRuntimeThemeResources(Resources, palette, glassEnabled, MotionEnabled)", settingsCode);
        Assert.DoesNotContain("ApplySettingsMaterialResources", settingsCode);
        var settingsView = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Settings", "GameSaveCenterSettingsView.xaml"));
        Assert.Contains("Background=\"{DynamicResource GscGlassStrongBrush}\"", settingsView);
        Assert.Contains("Background=\"{DynamicResource GscGlassFillBrush}\"", settingsView);
        Assert.Contains("Background=\"{DynamicResource GscSidebarBrush}\"", settingsView);
        Assert.Contains("Background=\"Transparent\"", settingsView);

        foreach (var xamlPath in new[]
                 {
                     Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "DesignTokens.xaml"),
                     Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml"),
                     Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Settings", "GameSaveCenterSettingsView.xaml")
                 })
        {
            var xaml = File.ReadAllText(xamlPath);
            Assert.DoesNotContain("{StaticResource GscAccentBrush}", xaml);
            Assert.DoesNotContain("{StaticResource GscAccentTintBrush}", xaml);
            Assert.DoesNotContain("{StaticResource GscAccentTintStrongBrush}", xaml);
            Assert.DoesNotContain("{StaticResource GscPrimaryButtonBrush}", xaml);
            Assert.Contains("{DynamicResource GscAccentBrush}", xaml);
        }

        var paletteSource = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Infrastructure", "AdaptiveThemePalette.cs"));
        var dashboard = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml"));
        var redesign = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "Redesign.xaml"));
        var tokens = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "DesignTokens.xaml"));
        var production = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "WpfUiProduction.xaml"));
        Assert.Contains("resources[\"GscErrorTintBrush\"]", paletteSource);
        Assert.Contains("resources[\"GscRestoreInfoFillBrush\"]", paletteSource);
        Assert.Contains("resources[\"GscSafetyFillBrush\"]", paletteSource);
        Assert.Contains("resources[\"GscAmbientWideWashBrush\"]", paletteSource);
        Assert.Contains("SemanticTint", paletteSource);
        Assert.Contains("resources[\"AccentBrush\"]", paletteSource);
        Assert.Contains("resources[\"AccentTintBrush\"]", paletteSource);
        Assert.Contains("resources[\"AccentStrokeBrush\"]", paletteSource);
        Assert.Contains("resources[\"GscSelectionTextBrush\"]", paletteSource);
        Assert.Contains("resources[\"GscSurfaceEffect\"]", paletteSource);
        Assert.Contains("resources[\"GscPrimaryButtonEffect\"]", paletteSource);
        Assert.Contains("ApplyGameBackgroundGlassResources", paletteSource);
        Assert.DoesNotContain("ApplySettingsMaterialResources", paletteSource);
        Assert.Contains("resources[\"GscPickerScrimBrush\"]", paletteSource);
        Assert.Contains("resources[\"GscPopupAllowsTransparency\"] = glassEnabled", paletteSource);
        Assert.Contains("if (!enabled) return null;", paletteSource);
        Assert.Contains("highContrast ? accent", paletteSource);
        Assert.DoesNotContain("{StaticResource GscAccentShadowColor}", dashboard);
        Assert.DoesNotContain("{StaticResource GscAccentShadowColor}", tokens);
        Assert.Contains("{DynamicResource GscAmbientWideWashBrush}", dashboard);
        Assert.Contains("ApplySelectedGameGlassResources", dashboardCode);
        Assert.DoesNotContain("RadialGradientBrush", dashboard);
        Assert.DoesNotContain("BlurEffect", dashboard);
        Assert.Contains("{DynamicResource GscSelectionTextBrush}", dashboard);
        Assert.Contains("{DynamicResource GscSelectionTextBrush}", tokens);
        Assert.Contains("x:Key=\"GscPickerScrimBrush\"", tokens);
        Assert.Contains("{DynamicResource GscSurfaceEffect}", dashboard);
        Assert.Contains("{DynamicResource GscPrimaryButtonEffect}", tokens);
        Assert.Contains("{DynamicResource GscSidebarEffect}", redesign);
        Assert.Contains("{DynamicResource GscDialogEffect}", redesign);
        Assert.Contains("{DynamicResource GscPopupEffect}", tokens);
        Assert.Contains("{DynamicResource GscSliderThumbEffect}", tokens);
        Assert.Contains("AllowsTransparency=\"{DynamicResource GscPopupAllowsTransparency}\"", tokens);
        Assert.Contains("PopupAnimation=\"{DynamicResource GscPopupAnimation}\"", tokens);
        Assert.Contains("HorizontalScrollBarVisibility=\"{TemplateBinding HorizontalScrollBarVisibility}\"", tokens);
        Assert.Contains("VerticalScrollBarVisibility=\"{TemplateBinding VerticalScrollBarVisibility}\"", tokens);
        Assert.Contains("HorizontalScrollBarVisibility=\"{TemplateBinding HorizontalScrollBarVisibility}\"", production);
        Assert.Contains("x:Key=\"GscElevatedSurface\"", tokens);
        Assert.Contains("x:Key=\"GscElevatedSurface\"", dashboard);
        Assert.Contains("x:Name=\"GameBrowserScrim\"", dashboard);
        Assert.Contains("Background=\"{DynamicResource GscPickerScrimBrush}\"", dashboard);
        Assert.Contains("x:Name=\"GameBrowserPanel\"", dashboard);
        Assert.Contains("Style=\"{StaticResource GscRedesignFloatingPickerCard}\"", dashboard);
        Assert.Contains("x:Name=\"GameDetailCard\" Grid.Row=\"0\" Grid.RowSpan=\"2\" Grid.Column=\"2\" Style=\"{StaticResource GscWorkspaceHostSurface}\"", dashboard);
        Assert.Contains("x:Key=\"GscWorkspaceHostSurface\"", dashboard);
    }

    [Fact]
    public void ProductionAdaptersResolveWpfUiButtonDefaultsInsideTheirOwnParseScope()
    {
        Exception? exception = null;
        ResourceDictionary? resources = null;

        var thread = new Thread(() =>
        {
            try
            {
                resources = (ResourceDictionary)XamlReader.Parse(@"
<ResourceDictionary xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
                    xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"">
    <ResourceDictionary.MergedDictionaries>
        <ResourceDictionary Source=""/GameSaveCenter.Playnite;component/Themes/DesignTokens.xaml""/>
        <ResourceDictionary Source=""/GameSaveCenter.Playnite;component/Themes/WpfUiProduction.xaml""/>
    </ResourceDictionary.MergedDictionaries>
</ResourceDictionary>");
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
        var buttonStyle = Assert.IsType<Style>(resources!["GscWpfUiButton"]);
        Assert.Equal(typeof(GameSaveCenter.Playnite.Controls.Button), buttonStyle.TargetType);
        Assert.IsAssignableFrom<Brush>(resources["AccentFillColorDefaultBrush"]);
        Assert.IsAssignableFrom<Brush>(resources["TextOnAccentFillColorPrimaryBrush"]);
    }

    [Fact]
    public void ProductionAdaptersOwnRoundedInputTemplatesAndPopupItems()
    {
        Exception? exception = null;
        ResourceDictionary? resources = null;

        var thread = new Thread(() =>
        {
            try
            {
                resources = (ResourceDictionary)XamlReader.Parse(@"
<ResourceDictionary xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
                    xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml""><ResourceDictionary.MergedDictionaries>
    <ResourceDictionary Source=""/GameSaveCenter.Playnite;component/Themes/DesignTokens.xaml""/>
    <ResourceDictionary Source=""/GameSaveCenter.Playnite;component/Themes/WpfUiProduction.xaml""/>
</ResourceDictionary.MergedDictionaries></ResourceDictionary>");
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
        Assert.IsType<ControlTemplate>(resources!["GscWpfUiTextBoxTemplate"]);
        Assert.IsType<ControlTemplate>(resources["GscWpfUiComboBoxTemplate"]);
        Assert.True(resources.Contains(typeof(ComboBoxItem)), "The local ComboBoxItem style must win over a bright host popup style.");
        Assert.IsType<Style>(resources["GscWpfUiFloatingSurface"]);

        var buttonStyle = Assert.IsType<Style>(resources["GscWpfUiButton"]);
        Assert.Contains(buttonStyle.Setters.OfType<Setter>(), setter =>
            setter.Property.Name == "CornerRadius" &&
            setter.Value is CornerRadius radius && radius == new CornerRadius(10));
        var comboStyle = Assert.IsType<Style>(resources["GscWpfUiComboBox"]);
        Assert.Contains(comboStyle.Setters.OfType<Setter>(), setter => setter.Property.Name == "Template");
    }

    [Fact]
    public void SharedButtonsAndTogglesKeepDemoStateLayersWithoutChangingTheirCommands()
    {
        var repositoryRoot = FindRepositoryRoot();
        var production = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "WpfUiProduction.xaml"));
        var tokens = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "DesignTokens.xaml"));
        var nativeControls = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Controls", "NativeWpfControls.cs"));

        Assert.Contains("x:Name=\"FocusOverlay\"", production);
        Assert.Contains("x:Name=\"HoverOverlay\"", production);
        Assert.Contains("x:Name=\"PressedOverlay\"", production);
        Assert.DoesNotContain("x:Name=\"ButtonHighlight\"", production);
        Assert.DoesNotContain("x:Name=\"TopHighlight\"", tokens);
        Assert.Contains("Padding=\"0\"", production);
        Assert.Contains("Margin=\"{TemplateBinding Padding}\"", production);
        Assert.Contains("Property=\"IsKeyboardFocusWithin\" Value=\"True\"", production);
        Assert.Contains("Themes/MotionTokens.xaml", production);
        Assert.Contains("Duration=\"{StaticResource GscMotionHover}\"", production);
        Assert.Contains("Duration=\"{StaticResource GscMotionPress}\"", production);
        Assert.Contains("<Setter Property=\"MotionEnabled\" Value=\"{DynamicResource GscToggleMotionEnabled}\"/>", production);
        Assert.Contains("GscOnAccentHoverOverlayBrush", production);
        Assert.Contains("GscOnAccentPressedOverlayBrush", production);
        Assert.Contains("<SolidColorBrush x:Key=\"GscOnAccentHoverOverlayBrush\"", tokens);
        Assert.Contains("<SolidColorBrush x:Key=\"GscOnAccentPressedOverlayBrush\"", tokens);
        Assert.Contains("<Setter Property=\"Foreground\" Value=\"{DynamicResource GscPrimaryTextBrush}\"/>", production);
        Assert.Contains("<Setter Property=\"Foreground\" Value=\"{DynamicResource GscOnAccentTextBrush}\"/>", production);
        Assert.Contains("TextElement.Foreground=\"{TemplateBinding Foreground}\"", production);
        Assert.Contains("<Setter Property=\"Foreground\" Value=\"{DynamicResource GscPrimaryTextBrush}\"/>", File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "Typography.xaml")));

        Assert.Contains("<ColumnDefinition Width=\"46\"/>", production);
        Assert.Contains("Width=\"40\" Height=\"23\" CornerRadius=\"11.5\"", production);
        Assert.DoesNotContain("RenderTransform.(TranslateTransform.X)", production);
        Assert.Contains("protected override void OnChecked(RoutedEventArgs e)", nativeControls);
        Assert.Contains("protected override void OnUnchecked(RoutedEventArgs e)", nativeControls);
        Assert.Contains("MoveThumb(animate: true)", nativeControls);
        Assert.Contains("EasingFunction = GscMotion.CreateEaseOut()", nativeControls);
        Assert.Contains("FillBehavior = FillBehavior.HoldEnd", nativeControls);
    }

    [Fact]
    public void SharedTextInputsAndComboItemsKeepDemoFocusAndSelectionLanguage()
    {
        var repositoryRoot = FindRepositoryRoot();
        var production = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "WpfUiProduction.xaml"));
        var tokens = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "DesignTokens.xaml"));
        var palette = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Infrastructure", "AdaptiveThemePalette.cs"));

        Assert.Contains("GscControlFocusFillBrush", production);
        Assert.Contains("GscControlFocusFillBrush", tokens);
        Assert.Contains("GscControlFocusFillBrush", palette);
        Assert.Contains("Width=\"40\" Height=\"23\" CornerRadius=\"11.5\"", production);
        Assert.Contains("Property=\"Background\" Value=\"{DynamicResource GscControlFocusFillBrush}\"", production);
        Assert.Contains("<Setter Property=\"Cursor\" Value=\"Hand\"/>", production);
        Assert.Contains("<Setter Property=\"FontWeight\" Value=\"Medium\"/>", production);
    }

    [Fact]
    public void SharedSliderDeclaresReadableTrackAndExpandedInputTarget()
    {
        var repositoryRoot = FindRepositoryRoot();
        XNamespace presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        XNamespace xaml = "http://schemas.microsoft.com/winfx/2006/xaml";
        var tokens = XDocument.Load(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "DesignTokens.xaml"));
        var sliderStyle = Assert.Single(tokens.Root!.Elements(presentation + "Style"),
            style => (string?)style.Attribute(xaml + "Key") == "GscSlider");
        var controlHeight = Assert.Single(sliderStyle.Elements(presentation + "Setter"),
            setter => (string?)setter.Attribute("Property") == "Height");
        Assert.Equal("32", (string?)controlHeight.Attribute("Value"));

        var track = Assert.Single(sliderStyle.Descendants(presentation + "Track"));
        var railSegments = track.Descendants(presentation + "Border")
            .Where(border => (string?)border.Attribute("Height") == "4")
            .ToArray();
        Assert.Equal(2, railSegments.Length);
        Assert.All(railSegments, rail => Assert.Equal("2", (string?)rail.Attribute("CornerRadius")));

        var thumb = Assert.Single(track.Descendants(presentation + "Thumb"));
        Assert.Equal("32", (string?)thumb.Attribute("Width"));
        Assert.Equal("32", (string?)thumb.Attribute("Height"));
        var visibleThumb = Assert.Single(thumb.Descendants(presentation + "Border"),
            border => (string?)border.Attribute(xaml + "Name") == "ThumbChrome");
        Assert.Equal("18", (string?)visibleThumb.Attribute("Width"));
        Assert.Equal("18", (string?)visibleThumb.Attribute("Height"));

        var settings = XDocument.Load(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Settings", "GameSaveCenterSettingsView.xaml"));
        var settingsSlider = Assert.Single(settings.Descendants(presentation + "Slider"),
            slider => (string?)slider.Attribute(xaml + "Name") == "GlassStrengthSlider");
        Assert.Equal("{StaticResource GscSlider}", (string?)settingsSlider.Attribute("Style"));
    }

    [Fact]
    public void ProductionAdaptersResolveGameSaveCenterTokensFromTheUserControlScope()
    {
        Exception? exception = null;

        var thread = new Thread(() =>
        {
            try
            {
                var host = (System.Windows.Controls.UserControl)XamlReader.Parse(@"
<UserControl xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
             xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml""
             xmlns:ui=""clr-namespace:GameSaveCenter.Playnite.Controls;assembly=GameSaveCenter.Playnite"">
    <UserControl.Resources>
        <ResourceDictionary>
            <ResourceDictionary.MergedDictionaries>
                <ResourceDictionary Source=""/GameSaveCenter.Playnite;component/Themes/DesignTokens.xaml""/>
                <ResourceDictionary Source=""/GameSaveCenter.Playnite;component/Themes/WpfUiProduction.xaml""/>
            </ResourceDictionary.MergedDictionaries>
        </ResourceDictionary>
    </UserControl.Resources>
    <StackPanel>
        <ui:Card Style=""{StaticResource GscWpfUiCard}""/>
        <ui:Button Style=""{StaticResource GscWpfUiButton}"" Content=""测试""/>
        <ui:ToggleSwitch Style=""{StaticResource GscWpfUiToggleSwitch}"" Content=""测试""/>
        <TextBox Style=""{StaticResource GscWpfUiTextBox}"" Text=""测试""/>
        <ComboBox Style=""{StaticResource GscWpfUiComboBox}""/>
    </StackPanel>
</UserControl>");

                host.Measure(new Size(1024, 768));
                host.Arrange(new Rect(0, 0, 1024, 768));
                host.UpdateLayout();
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
    }

    [Fact]
    public void EmbeddedPlayniteViewsDoNotRegisterWindowScopedContentDialogHosts()
    {
        var repositoryRoot = FindRepositoryRoot();
        var pluginSourceDirectory = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite");
        var dashboard = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml"));
        var settings = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Settings", "GameSaveCenterSettingsView.xaml"));
        var probe = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "Development", "UiFrameworkProbeView.xaml"));
        var dashboardCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml.cs"));
        var settingsCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Settings", "GameSaveCenterSettingsView.xaml.cs"));

        Assert.DoesNotContain("<ui:ContentDialogHost", dashboard);
        Assert.DoesNotContain("<ui:ContentDialogHost", settings);
        Assert.DoesNotContain("<ui:ContentDialogHost", probe);
        Assert.DoesNotContain("new ContentDialog(", dashboardCode);
        Assert.DoesNotContain("new ContentDialog(", settingsCode);
        Assert.Contains("ShowFallbackConfirmation", dashboardCode);
        Assert.Contains("MessageBox.Show", settingsCode);

        foreach (var xamlPath in Directory.GetFiles(pluginSourceDirectory, "*.xaml", SearchOption.AllDirectories))
        {
            Assert.DoesNotContain("<ui:ContentDialogHost", File.ReadAllText(xamlPath));
        }

        foreach (var sourcePath in Directory.GetFiles(pluginSourceDirectory, "*.cs", SearchOption.AllDirectories))
        {
            Assert.DoesNotContain("new ContentDialog(", File.ReadAllText(sourcePath));
        }
    }

    [Fact]
    public void FixedAmbientMaterialLayersUseTheOpaqueAccessibilityFallback()
    {
        var repositoryRoot = FindRepositoryRoot();
        var dashboardCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml.cs"));
        var settingsCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Settings", "GameSaveCenterSettingsView.xaml.cs"));

        Assert.Contains("AmbientGlowLayer.Visibility = glassEnabled ? Visibility.Visible : Visibility.Collapsed", dashboardCode);
        Assert.Contains("SettingsAmbientLayer.Visibility = glassEnabled ? Visibility.Visible : Visibility.Collapsed", settingsCode);
        Assert.Contains("&& !SystemParameters.HighContrast", settingsCode);
    }

    [Fact]
    public void SharedMotionPrimitivesCloneFrozenTransformsBeforeTheyAreAnimated()
    {
        Exception? exception = null;

        var thread = new Thread(() =>
        {
            try
            {
                var translateElement = new System.Windows.Controls.Border { RenderTransform = new TranslateTransform(2, 3) };
                var frozenTranslate = (TranslateTransform)translateElement.RenderTransform;
                frozenTranslate.Freeze();

                var scaleElement = new System.Windows.Controls.Border { RenderTransform = new ScaleTransform(1, 1) };
                var frozenScale = (ScaleTransform)scaleElement.RenderTransform;
                frozenScale.Freeze();

                var translateMethod = typeof(GscMotion).GetMethod(
                    "GetMutableTranslateTransform",
                    BindingFlags.Static | BindingFlags.NonPublic);
                var scaleMethod = typeof(GscMotion).GetMethod(
                    "GetMutableScaleTransform",
                    BindingFlags.Static | BindingFlags.NonPublic);

                var mutableTranslate = Assert.IsType<TranslateTransform>(translateMethod!.Invoke(null, new object[] { translateElement }));
                var mutableScale = Assert.IsType<ScaleTransform>(scaleMethod!.Invoke(null, new object[] { scaleElement }));

                Assert.NotSame(frozenTranslate, mutableTranslate);
                Assert.NotSame(frozenScale, mutableScale);
                Assert.False(mutableTranslate.IsFrozen);
                Assert.False(mutableScale.IsFrozen);
                Assert.Same(mutableTranslate, translateElement.RenderTransform);
                Assert.Same(mutableScale, scaleElement.RenderTransform);
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
    }

    [Fact]
    public void SaveWorkspaceKeepsAllPrimaryCommandsReachableAtHighDpi()
    {
        var repositoryRoot = FindRepositoryRoot();
        var dashboard = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml"));
        var saves = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "SaveCenterView.xaml"));

        Assert.Contains("x:Name=\"GameHeaderActions\"", dashboard);
        Assert.Contains("<WrapPanel x:Name=\"GameHeaderActions\"", dashboard);
        Assert.Contains("Command=\"{Binding BackupSelectedCommand}\"", dashboard);
        Assert.Contains("Command=\"{Binding ValidateCommand}\"", dashboard);
        Assert.Contains("Command=\"{Binding DetectPathsCommand}\"", dashboard);
        Assert.Contains("Click=\"OnTogglePolicy\"", dashboard);

        var saveDocument = XDocument.Parse(saves);
        var timeColumn = saveDocument.Descendants().Single(element =>
            element.Name.LocalName == "DataGridTemplateColumn"
            && element.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value == "SaveHistoryTimeColumn");
        Assert.Equal("时间", timeColumn.Attribute("Header")?.Value);
        Assert.Equal("{Binding CreatedRelativeDisplay, Mode=OneWay}", timeColumn.Attribute("ClipboardContentBinding")?.Value);
        Assert.Contains("CreatedFullDisplay", saves);
    }

    [LegacyProductionUiBaselineFact]
    public void TaskWorkspaceKeepsRecoveryActionsReachableWhenDetailsWrap()
    {
        var repositoryRoot = FindRepositoryRoot();
        var task = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "TaskCenterView.xaml"));

        Assert.Contains("x:Name=\"TaskFiltersPanel\"", task);
        Assert.Contains("<WrapPanel x:Name=\"TaskDetailActions\"", task);
        Assert.Contains("Command=\"{Binding CopyTaskErrorCommand}\"", task);
        Assert.Contains("Command=\"{Binding RetryTaskCommand}\"", task);
        Assert.Contains("Command=\"{Binding CancelTaskCommand}\"", task);
        Assert.Contains("筛选不会取消、重排或重新执行后台任务", task);
    }

    [Fact]
    public void TaskSummaryMatchesDemoStateBreakdownWithRealCounts()
    {
        var repositoryRoot = FindRepositoryRoot();
        var taskPath = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "TaskCenterView.xaml");
        var task = File.ReadAllText(taskPath);
        var taskCode = File.ReadAllText(taskPath + ".cs");
        var viewModel = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "ViewModels", "DashboardViewModel.cs"));

        Assert.Contains("x:Name=\"TaskSummaryPanel\" Grid.Row=\"0\" Grid.ColumnSpan=\"3\" Style=\"{StaticResource TaskBrowserSwitchablePanel}\"", task);
        Assert.Contains("<Style x:Key=\"TaskBrowserSwitchablePanel\" TargetType=\"Border\" BasedOn=\"{StaticResource GscRedesignSectionCard}\">", task);
        Assert.Contains("<Rectangle Grid.Column=\"1\" Width=\"1\" Fill=\"{DynamicResource GscTableDividerBrush}\"", task);
        Assert.Contains("<Rectangle Grid.Column=\"3\" Width=\"1\" Fill=\"{DynamicResource GscTableDividerBrush}\"", task);
        Assert.Contains("<Rectangle Grid.Column=\"5\" Width=\"1\" Fill=\"{DynamicResource GscTableDividerBrush}\"", task);
        Assert.Contains("<StackPanel Grid.Column=\"2\" Margin=\"14,2,14,0\">", task);
        Assert.Contains("<StackPanel Grid.Column=\"4\" Margin=\"14,2,14,0\">", task);
        Assert.Contains("<StackPanel Grid.Column=\"6\" Margin=\"14,2,14,0\">", task);
        var summaryStart = task.IndexOf("x:Name=\"TaskSummaryPanel\"", StringComparison.Ordinal);
        var summaryEnd = task.IndexOf("</Border>", summaryStart, StringComparison.Ordinal);
        var summary = task.Substring(summaryStart, summaryEnd - summaryStart);
        var taskColumns = Regex.Matches(summary, "<ColumnDefinition Width=\"([^\"]+)\"/>")
            .Cast<Match>()
            .Select(match => match.Groups[1].Value)
            .ToArray();
        Assert.Equal(new[] { "*", "Auto", "*", "Auto", "*", "Auto", "*" }, taskColumns);
        Assert.Equal(3, Regex.Matches(summary, "<Rectangle Grid.Column=\"[135]\" Width=\"1\"").Count);
        Assert.DoesNotMatch("<Rectangle Grid.Column=\"[0246]\"", summary);
        Assert.Contains("{Binding RunningTaskCount, Mode=OneWay}", task);
        Assert.Contains("{Binding TaskWaitingSummary, Mode=OneWay}", task);
        Assert.Contains("{Binding RetryableTaskCount, Mode=OneWay}", task);
        Assert.Contains("{Binding TaskRetrySummary, Mode=OneWay}", task);
        Assert.Contains("{Binding CompletedTaskCount, Mode=OneWay}", task);
        Assert.Contains("{Binding TaskTotalCount, Mode=OneWay}", task);
        Assert.Contains("{Binding TaskTotalCountLabel, Mode=OneWay}", task);
        Assert.Contains("TaskHistoryScopeOptions", task);
        Assert.Contains("TaskHistoryRangeOptions", task);
        Assert.Contains("TaskLoadedSummary", task);
        Assert.Contains("public Border TaskSummaryPanelElement => TaskSummaryPanel", taskCode);
        Assert.Contains("public int RunningTaskCount => TaskSummary.RunningCount", viewModel);
        Assert.Contains("public int RetryableTaskCount => TasksView?.Cast<TaskStatusDto>().Count(CanRetryTask)", viewModel);
        Assert.Contains("public int CompletedTaskCount => todaySucceededTaskCount", viewModel);
        Assert.Contains("OnPropertyChanged(nameof(RetryableTaskCount))", viewModel);
    }

    [Fact]
    public void GlobalWorkspaceViewsHaveOneVisibleMigrationEntryAndKeepVirtualization()
    {
        var repositoryRoot = FindRepositoryRoot();
        var dashboard = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml"));
        var dashboardCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml.cs"));
        var media = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MediaCenterView.xaml"));
        var maintenance = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MaintenanceView.xaml"));
        var saves = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "SaveCenterView.xaml"));
        var trainers = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "TrainerCenterView.xaml"));
        var redesign = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "Redesign.xaml"));

        foreach (var marker in new[] { "MediaWorkspaceTab", "MaintenanceWorkspaceTab", "SaveWorkspaceTab", "TrainerWorkspaceTab" })
            Assert.Contains($"x:Name=\"{marker}\"", dashboard);
        foreach (var legacy in new[] { "OverviewTab", "SaveHistoryTab", "CandidateTab", "TrainerTab", "MediaTab", "TaskTab", "DiagnosticTab", "DeviceStatusTab", "LogsTab", "UiFrameworkProbeTab" })
            Assert.DoesNotContain($"x:Name=\"{legacy}\"", dashboard);
        Assert.DoesNotContain("SetVisibility(MediaTab, false)", dashboardCode);
        Assert.DoesNotContain("SetVisibility(DiagnosticTab, false)", dashboardCode);
        Assert.DoesNotContain("SetVisibility(SaveHistoryTab, false)", dashboardCode);
        Assert.DoesNotContain("SetVisibility(TrainerTab, false)", dashboardCode);
        Assert.Contains("x:Key=\"GscRedesignWorkspaceDataGrid\"", redesign);
        Assert.Contains("VirtualizingPanel.IsVirtualizing\" Value=\"True\"", redesign);
        Assert.Contains("VirtualizingPanel.VirtualizationMode\" Value=\"Recycling\"", redesign);
        foreach (var view in new[] { media, maintenance, saves, trainers })
        {
            Assert.True(view.Contains("GscRedesignWorkspaceDataGrid") || view.Contains("VirtualizingPanel.IsVirtualizing=\"True\"") || view.Contains("EnableRowVirtualization\" Value=\"True\""));
            Assert.True(view.Contains("GscRedesignWorkspaceDataGrid") || view.Contains("VirtualizingPanel.VirtualizationMode=\"Recycling\"") || view.Contains("EnableColumnVirtualization\" Value=\"True\""));
            Assert.Contains("DynamicResource GscPrimaryTextBrush", view);
        }
        Assert.Contains("AssignInboxMediaCommand", media);
        Assert.Contains("RefreshDiagnosticsCommand", maintenance);
        Assert.Contains("RestoreCommand", saves);
        Assert.Contains("DownloadTrainerCommand", trainers);
    }

    [LegacyProductionUiBaselineFact]
    public void SharedDataGridChromeCoversHeadersCellsAndRowsAcrossExtractedWorkspaces()
    {
        var repositoryRoot = FindRepositoryRoot();
        var production = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "WpfUiProduction.xaml"));
        var designTokens = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "DesignTokens.xaml"));
        var redesign = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "Redesign.xaml"));

        Assert.Contains("<Style TargetType=\"DataGridColumnHeader\">", production);
        Assert.Contains("<Style TargetType=\"DataGridCell\">", production);
        Assert.Contains("<Style TargetType=\"DataGridRow\">", production);
        Assert.Contains("<Style TargetType=\"DataGrid\">", production);
        Assert.Contains("AlternatingRowBackground\" Value=\"{DynamicResource GscTableAlternateRowBrush}\"", production);
        Assert.Contains("RowHeight\" Value=\"{DynamicResource GscTableRowHeight}\"", production);
        Assert.Contains("ColumnHeaderHeight\" Value=\"{DynamicResource GscTableHeaderHeight}\"", production);
        Assert.Contains("HorizontalGridLinesBrush\" Value=\"{DynamicResource GscTableDividerBrush}\"", production);
        Assert.Contains("VerticalContentAlignment\" Value=\"Top\"", production);
        Assert.Contains("ScrollViewer.VerticalContentAlignment\" Value=\"Top\"", production);
        Assert.Contains("<Style TargetType=\"DataGridColumnHeadersPresenter\">", production);
        Assert.Contains("OverridesDefaultStyle\" Value=\"True\"", production);
        // Keep the shared DataGrid on WPF's stable panning contract while using the shared
        // rounded selection template for the row surface.
        Assert.Contains("KeyboardNavigation.TabNavigation\" Value=\"Local\"", production);
        Assert.Contains("KeyboardNavigation.DirectionalNavigation\" Value=\"Contained\"", production);
        Assert.Contains("VirtualizingPanel.VirtualizationMode\" Value=\"Recycling\"", production);
        Assert.Contains("GscTableHeaderBrush", production);
        Assert.Contains("RowBackground\" Value=\"{DynamicResource GscTableRowBrush}\"", production);
        Assert.Contains("TextOptions.TextFormattingMode\" Value=\"Display\"", production);
        Assert.Contains("GscRowHoverBrush", production);
        Assert.Contains("GscAccentTintBrush", production);
        Assert.Contains("CornerRadius=\"10\"", production);
        Assert.Contains("Property=\"MinHeight\" Value=\"{DynamicResource GscTableRowHeight}\"", production);
        Assert.Contains("Text columns read naturally from the leading edge", production);
        Assert.Contains("x:Key=\"GscStableDataGridRow\"", production);
        Assert.Contains("TargetType=\"DataGridRow\">", production);
        Assert.Contains("x:Key=\"GscRoundedDataGridRowTemplate\"", production);
        var stableRow = XDocument.Parse(production).Descendants().Single(element =>
            element.Name.LocalName == "Style"
            && element.Attribute(XName.Get("Key", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value == "GscStableDataGridRow");
        Assert.Contains(stableRow.Descendants(), element =>
            element.Name.LocalName == "Setter" && element.Attribute("Property")?.Value == "Template"
                && (element.Attribute("Value")?.Value ?? "").Contains("GscRoundedDataGridRowTemplate"));
        foreach (var viewFile in new[] { "SaveCenterView.xaml", "TaskCenterView.xaml", "MaintenanceView.xaml" })
        {
            var viewText = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", viewFile));
            Assert.Contains("RowStyle=\"{StaticResource GscStableDataGridRow}\"", viewText);
        }
        Assert.Contains("<Style TargetType=\"DataGridCell\">", production);
        Assert.Contains("infra:DataGridStarFill.Enabled\" Value=\"True\"", production);
        Assert.Contains("<Setter Property=\"HorizontalContentAlignment\" Value=\"Left\"/>", production);
        Assert.Contains("x:Name=\"SortGlyph\"", production);
        Assert.Contains("Property=\"SortDirection\" Value=\"Ascending\"", production);
        Assert.Contains("Property=\"SortDirection\" Value=\"Descending\"", production);
        Assert.Contains("CanUserResizeColumns\" Value=\"True\"", production);
        Assert.Contains("MinColumnWidth\" Value=\"64\"", production);
        Assert.Contains("x:Name=\"PART_LeftHeaderGripper\"", production);
        Assert.Contains("x:Name=\"PART_RightHeaderGripper\"", production);
        Assert.Contains("ColumnDefinition Width=\"22\" MinWidth=\"22\"", production);
        Assert.Contains("x:Key=\"GscTableRowHeight\"", designTokens);
        Assert.Contains("x:Key=\"GscTableMinHeight\"", designTokens);
        Assert.Contains("x:Key=\"GscTableViewportHeight\"", designTokens);
        Assert.Contains("x:Key=\"GscTableRowHeightComfortable\">52</sys:Double>", designTokens);
        Assert.Contains("x:Key=\"GscTableRowHeightCompact\">44</sys:Double>", designTokens);
        Assert.Contains("x:Key=\"GscTableRowHeight\">52</sys:Double>", designTokens);
        Assert.Contains("x:Key=\"GscTableMinHeight\">0</sys:Double>", designTokens);
        Assert.Contains("x:Key=\"GscTableViewportHeight\">720</sys:Double>", designTokens);
        Assert.Contains("x:Key=\"GscTableHeaderHeight\">42</sys:Double>", designTokens);
        Assert.Contains("x:Key=\"GscTableHeaderHeightComfortable\">42</sys:Double>", designTokens);
        Assert.Contains("x:Key=\"GscTableHeaderHeightCompact\">38</sys:Double>", designTokens);
        Assert.Contains("x:Key=\"GscTableCellPaddingComfortable\">12,0</Thickness>", designTokens);
        Assert.Contains("x:Key=\"GscTableCellPaddingCompact\">10,0</Thickness>", designTokens);
        Assert.Contains("Padding\" Value=\"{DynamicResource GscTableCellPadding}\"", production);
        Assert.Contains("<Setter Property=\"ClipToBounds\" Value=\"True\"/>", redesign);
        Assert.DoesNotContain("Property=\"Height\" Value=\"{DynamicResource GscTableViewportHeight}\"", production);
        Assert.DoesNotContain("Property=\"Height\" Value=\"{DynamicResource GscTableViewportHeight}\"", File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml")));
        Assert.Contains("x:Key=\"GscTableHeaderHeight\"", designTokens);
        Assert.Contains("x:Key=\"GscTableAlternateRowBrush\"", designTokens);
        Assert.Contains("x:Key=\"GscTableRowBrush\"", designTokens);
        Assert.Contains("x:Key=\"GscPageScrollViewer\"", designTokens);
        Assert.Contains("x:Key=\"GscInspectorScrollViewer\"", designTokens);

        Assert.Contains("x:Key=\"GscRedesignTableFrame\"", redesign);
        Assert.Contains("CornerRadius\" Value=\"{StaticResource GscGeometryCornerTable}\"", redesign);
        var geometryTokens = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "GeometryTokens.xaml"));
        Assert.Contains("x:Key=\"GscGeometryCornerTable\">12</CornerRadius>", geometryTokens);
        Assert.Contains("x:Key=\"GscHairlineThickness\">1</Thickness>", geometryTokens);

        foreach (var relativePath in new[]
        {
            "Themes/DesignTokens.xaml",
            "Themes/Redesign.xaml",
            "Themes/WpfUiProduction.xaml",
            "Themes/AcrylicProductionResources.xaml",
            "Themes/AcrylicReferenceControls.xaml",
            "Views/AcrylicProductionShellView.xaml",
            "Views/DashboardView.xaml",
            "Views/MaintenanceView.xaml",
            "Views/MediaCenterView.xaml",
            "Views/OverviewView.xaml",
            "Views/SaveCenterView.xaml",
            "Views/TaskCenterView.xaml",
            "Views/TrainerCenterView.xaml",
            "Settings/GameSaveCenterSettingsView.xaml",
            "Views/Development/UiFrameworkProbeView.xaml"
        })
        {
            var source = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", relativePath.Replace('/', Path.DirectorySeparatorChar)));
            var document = XDocument.Parse(source);
            var literalOneDipBorders = document.Descendants().Where(element =>
                element.Attributes().Any(attribute => attribute.Name.LocalName == "BorderThickness" && attribute.Value == "1")
                || (element.Name.LocalName == "Setter"
                    && element.Attribute("Property")?.Value == "BorderThickness"
                    && element.Attribute("Value")?.Value == "1"));
            Assert.Empty(literalOneDipBorders);
            Assert.Contains("GscHairlineThickness", source);
        }

        // Dashboard keeps a compatibility-scope row style while the extracted workspaces use
        // the shared dictionary. Both templates must retain the same WPF selective-scrolling
        // contract so a host theme cannot silently break horizontal scrolling in one scope.
        Assert.Contains("<SelectiveScrollingGrid>", File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml")));
        Assert.Contains("<DataGridDetailsPresenter", File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml")));

        // OverviewView hosts the recent-activity tile list instead of a DataGrid table now,
        // so the shared table chrome contract is verified on the remaining table workspaces.
        foreach (var workspace in new[] { "SaveCenterView.xaml", "TaskCenterView.xaml", "MaintenanceView.xaml" })
        {
            var text = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", workspace));
            Assert.Contains("BasedOn=\"{StaticResource {x:Type DataGrid}}\"", text);
            Assert.Contains("ScrollViewer.HorizontalScrollBarVisibility\" Value=\"Disabled\"", text);
            Assert.Contains("ScrollViewer.VerticalScrollBarVisibility\" Value=\"Auto\"", text);
            Assert.Contains("EnableRowVirtualization\" Value=\"True\"", text);
            Assert.Contains("EnableColumnVirtualization\" Value=\"True\"", text);
            Assert.DoesNotContain("Property=\"MinHeight\" Value=\"{DynamicResource GscWorkspaceTableMinHeight}\"", text);
            Assert.DoesNotContain("Property=\"Height\" Value=\"Auto\"", text);
            Assert.Contains("Property=\"RowHeight\" Value=\"{DynamicResource GscTableRowHeight}\"", text);
            Assert.Contains("Property=\"ColumnHeaderHeight\" Value=\"{DynamicResource GscTableHeaderHeight}\"", text);
            Assert.Contains("Property=\"AlternatingRowBackground\" Value=\"{DynamicResource GscTableAlternateRowBrush}\"", text);
            Assert.DoesNotContain("x:Name=\"SavePageScrollViewer\"", text);
            Assert.DoesNotContain("x:Name=\"TrainerPageScrollViewer\"", text);
            Assert.DoesNotContain("x:Name=\"MediaPageScrollViewer\"", text);
            Assert.DoesNotContain("x:Name=\"MaintenancePageScrollViewer\"", text);
            if (workspace == "SaveCenterView.xaml")
            {
                Assert.Contains("x:Name=\"SaveHistoryPageScrollViewer\"", text);
                Assert.Contains("x:Name=\"SaveCandidatePageScrollViewer\"", text);
            }
            if (workspace == "TaskCenterView.xaml")
                Assert.Contains("x:Name=\"TaskPageScrollViewer\"", text);
            Assert.DoesNotContain("BlurEffect", text);
        }
    }

    [Fact]
    public void DashboardDataGridHeaderKeepsSortGlyphAndResizePartsVisible()
    {
        var repositoryRoot = FindRepositoryRoot();
        var dashboard = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml"));

        // Dashboard retains a local compatibility scope, so keep its header contract
        // explicitly covered alongside the shared extracted-workspace template.
        Assert.Contains("CanUserResizeColumns\" Value=\"True\"", dashboard);
        Assert.Contains("x:Name=\"PART_LeftHeaderGripper\"", dashboard);
        Assert.Contains("x:Name=\"PART_RightHeaderGripper\"", dashboard);
        Assert.Contains("<ColumnDefinition Width=\"22\" MinWidth=\"22\"/>", dashboard);
        Assert.Contains("Grid.Column=\"1\" Data=\"M 0 5 L 5 0 L 10 5\"", dashboard);
    }

    [Fact]
    public void TableDensitySettingUsesSharedTokensWithoutChangingBodyTypography()
    {
        var repositoryRoot = FindRepositoryRoot();
        var settingsView = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Settings", "GameSaveCenterSettingsView.xaml"));
        var settingsCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Settings", "GameSaveCenterSettingsView.xaml.cs"));
        var dashboardCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml.cs"));
        var production = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "WpfUiProduction.xaml"));
        var designTokens = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "DesignTokens.xaml"));

        Assert.Contains("x:Name=\"TableDensitySelector\"", settingsView);
        Assert.Contains("SelectedValue=\"{Binding DefaultTableDensityMode", settingsView);
        Assert.Contains("SelectionChanged=\"OnVisualSettingChanged\"", settingsView);
        Assert.Contains("GscTableRowHeightComfortable\">52</sys:Double>", designTokens);
        Assert.Contains("GscTableRowHeightCompact\">44</sys:Double>", designTokens);
        Assert.Contains("TableDensityPolicy.ApplyResources(this, CurrentSettings?.DefaultTableDensityMode)", settingsCode);
        Assert.Contains("TableDensityPolicy.ApplyResources(workspaceView, plugin.Settings.DefaultTableDensityMode)", dashboardCode);
        Assert.Contains("ApplyResponsiveLayout(ActualWidth, ActualHeight)", dashboardCode);
        Assert.Contains("FontSize\" Value=\"{DynamicResource GscBodyFontSize}\"", production);
        Assert.Contains("只减少行高与单元格横向留白，正文字号不变", settingsView);
    }

    [Fact]
    public void MediaInboxUsesStableLargeDataVirtualizationAndMaintenanceHeadersOwnTheirTheme()
    {
        var repositoryRoot = FindRepositoryRoot();
        var media = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MediaCenterView.xaml"));
        var maintenance = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MaintenanceView.xaml"));
        var maintenanceCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MaintenanceView.xaml.cs"));

        Assert.Contains("VirtualizingPanel.ScrollUnit\" Value=\"Item\"", media);
        Assert.Contains("x:Name=\"MediaInboxGrid\"", media);
        Assert.Contains("x:Name=\"MediaGrid\"", media);
        Assert.Contains("VerticalContentAlignment=\"Top\"", media);
        var production = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "WpfUiProduction.xaml"));
        Assert.Contains("<Style TargetType=\"ListBox\">", production);
        Assert.Contains("<Setter Property=\"VerticalContentAlignment\" Value=\"Top\"/>", production);
        Assert.Contains("<Setter Property=\"ScrollViewer.VerticalContentAlignment\" Value=\"Top\"/>", production);
        Assert.Contains("BasedOn=\"{StaticResource GscRedesignWorkspaceDataGrid}\"", media);
        Assert.Contains("EnableRowVirtualization\" Value=\"True\"", media);
        Assert.Contains("VirtualizingPanel.VirtualizationMode\" Value=\"Standard\"", media);
        Assert.Contains("EnableColumnVirtualization\" Value=\"False\"", media);
        Assert.Contains("infra:DataGridStarFill.Enabled\" Value=\"False\"", media);
        Assert.DoesNotContain("VirtualizingPanel.VirtualizationMode\" Value=\"Recycling\"", media);
        Assert.Contains("x:Key=\"MediaInboxStableRowStyle\"", media);
        Assert.Contains("RowStyle=\"{StaticResource MediaInboxStableRowStyle}\"", media);
        Assert.Contains("HeaderStyle=\"{StaticResource MediaMiddleColumnHeader}\" Header=\"类型\"", media);
        Assert.Contains("HeaderStyle=\"{StaticResource MediaMiddleColumnHeader}\" Header=\"来源\"", media);
        Assert.Contains("HeaderStyle=\"{StaticResource MediaMiddleColumnHeader}\" Header=\"文件\"", media);
        var mediaCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MediaCenterView.xaml.cs"));
        Assert.DoesNotContain("MediaInboxGrid.Loaded += InboxGridLoaded", mediaCode);
        Assert.DoesNotContain("ConfigureInboxGrid", mediaCode);
        Assert.DoesNotContain("InboxGridSizeChanged", mediaCode);
        Assert.DoesNotContain("FindVisualChild", mediaCode);
        Assert.DoesNotContain("ScrollViewer.Background=\"{DynamicResource GscGlassStrongBrush}\"", media);
        Assert.Contains("ColumnHeaderStyle\" Value=\"{StaticResource MediaInboxColumnHeaderStyle}\"", media);
        Assert.Contains("HeaderStyle=\"{StaticResource MaintenanceLastColumnHeader}\" Header=\"问题\"", maintenance);
        Assert.Contains("DataGridLoaded", maintenanceCode);
        Assert.DoesNotContain("AddHandler(FrameworkElement.LoadedEvent, new RoutedEventHandler(ApplyHeaderTheme), true)", maintenanceCode);
        Assert.Contains("ApplyMediaInboxPage(inbox, reset: true, collectionMode: \"待归类\", selectedId: selectedId)", File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "ViewModels", "DashboardViewModel.Media.cs")));
        var mediaViewModel = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "ViewModels", "DashboardViewModel.Media.cs"));
        Assert.Contains("MediaPageSize = 200", mediaViewModel);
        Assert.Contains("MediaInboxPageHasMore", mediaViewModel);
        Assert.Contains("MediaInboxLoadedSummary", mediaViewModel);
        Assert.Contains("Cursor = reset", mediaViewModel);
        Assert.DoesNotContain("LoadMediaInboxPagesAsync", mediaViewModel);
        Assert.DoesNotContain("MaximumMediaInboxItems", mediaViewModel);
        Assert.DoesNotContain("if (loadInbox) await LoadInboxAsync();", File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "ViewModels", "DashboardViewModel.cs")));
    }

    [Fact]
    public void MaintenanceDataGridsDeclareExplicitFirstAndLastHeaderStyles()
    {
        var repositoryRoot = FindRepositoryRoot();
        var maintenancePath = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MaintenanceView.xaml");
        var document = XDocument.Parse(File.ReadAllText(maintenancePath));
        var dataGrids = document.Descendants()
            .Where(element => element.Name.LocalName == "DataGrid")
            .ToList();

        Assert.Equal(9, dataGrids.Count);

        foreach (var dataGrid in dataGrids)
        {
            var columns = dataGrid.Descendants()
                .Where(element => element.Name.LocalName is "DataGridTextColumn" or "DataGridTemplateColumn")
                .ToList();

            Assert.NotEmpty(columns);
            Assert.Equal("{StaticResource MaintenanceFirstColumnHeader}", columns[0].Attribute("HeaderStyle")?.Value);

            var lastHeaderStyle = columns[columns.Count - 1].Attribute("HeaderStyle")?.Value;
            Assert.Contains(lastHeaderStyle, new[]
            {
                "{StaticResource MaintenanceLastColumnHeader}",
                "{DynamicResource GscLastColumnHeader}"
            });
        }
    }

    [Fact]
    public void MediaInboxInspectorKeepsActionsOutsideTheGridScrollSurface()
    {
        var repositoryRoot = FindRepositoryRoot();
        var mediaPath = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MediaCenterView.xaml");
        var document = XDocument.Parse(File.ReadAllText(mediaPath));
        var tabItem = document.Descendants()
            .Single(element => element.Name.LocalName == "TabItem" && element.Attribute("Header")?.Value == "待归类");
        var xamlName = XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml");
        var tabGrid = tabItem.Descendants().Single(element => element.Name.LocalName == "Grid"
            && element.Attribute(xamlName)?.Value == "MediaInboxPageSurface");
        Assert.Equal("Grid", tabGrid.Name.LocalName);

        var rowHeights = tabGrid.Elements().Single(element => element.Name.LocalName == "Grid.RowDefinitions")
            .Elements()
            .Where(element => element.Name.LocalName == "RowDefinition")
            .Select(element => element.Attribute("Height")?.Value)
            .ToList();
        Assert.Equal(new[] { "Auto", "*", "Auto" }, rowHeights);

        var inboxGrid = document.Descendants()
            .Single(element => element.Name.LocalName == "DataGrid" && element.Attribute(xamlName)?.Value == "MediaInboxGrid");
        var tableFrame = inboxGrid.Ancestors()
            .FirstOrDefault(element => element.Name.LocalName == "Border"
                && (element.Attribute("Style")?.Value ?? "").Contains("MediaTableFrame"));
        Assert.NotNull(tableFrame);
        Assert.Equal("0", tableFrame.Attribute("Grid.Row")?.Value);
        var inboxLayout = tabItem.Descendants()
            .Single(element => element.Name.LocalName == "Grid"
                && element.Attribute(xamlName)?.Value == "MediaInboxLayout");
        Assert.Equal("1", inboxLayout.Attribute("Grid.Row")?.Value);

        var inspector = tabGrid.Descendants()
            .Single(element => element.Name.LocalName == "ScrollViewer"
                && element.Attribute(xamlName)?.Value == "MediaInboxInspectorScrollViewer");
        var inspectorFrame = inspector.Parent!;
        Assert.Equal("Border", inspectorFrame.Name.LocalName);
        Assert.Equal("MediaInboxInspectorFrame", inspectorFrame.Attribute(xamlName)?.Value);
        Assert.Equal("0", inspectorFrame.Attribute("Grid.Row")?.Value);
        Assert.Equal("2", inspectorFrame.Attribute("Grid.Column")?.Value);
        Assert.Equal("True", inspectorFrame.Attribute("ClipToBounds")?.Value);
        Assert.DoesNotContain(inspector.Ancestors(), element => element.Attribute(xamlName)?.Value == "MediaInboxPageScrollViewer");
        Assert.False(inspector.Ancestors().Contains(tableFrame),
            "待归类预览、确认/忽略按钮与归类目标不能放进 MediaInboxGrid 的滚动面。");
        Assert.Contains(inspector.Descendants(), element => element.Attribute("Command")?.Value == "{Binding AssignInboxMediaCommand}");
        Assert.Contains(inspector.Descendants(), element => element.Attribute("Command")?.Value == "{Binding IgnoreInboxMediaCommand}");
        Assert.Contains(inspector.Descendants(), element => element.Attribute("Command")?.Value == "{Binding RestoreIgnoredMediaBatchCommand}");
        Assert.Contains(inspector.Descendants(), element => element.Attribute("ItemsSource")?.Value == "{Binding MediaClassificationPreview.Items}");
        Assert.Contains(inspector.Descendants(), element => element.Attribute("Text")?.Value == "{Binding SelectedGame.Name, Mode=OneWay, TargetNullValue=未选择游戏, FallbackValue=未选择游戏}");
    }

    [Fact]
    public void MediaInboxSupportsNonIntrusiveBatchClassificationActions()
    {
        var repositoryRoot = FindRepositoryRoot();
        var mediaPath = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MediaCenterView.xaml");
        var media = File.ReadAllText(mediaPath);
        var mediaCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MediaCenterView.xaml.cs"));
        var viewModel = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "ViewModels", "DashboardViewModel.Media.cs"));
        var commands = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "ViewModels", "DashboardViewModel.cs"));
        var messages = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Contracts", "MessageTypes.cs"));
        var contracts = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Contracts", "OperationDtos.cs"));
        var mediaDocument = XDocument.Parse(media);
        XName xamlName = XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml");
        var resetColumnWidth = mediaDocument.Descendants()
            .Single(element => element.Attribute(xamlName)?.Value == "MediaInboxResetColumnWidthButton");
        var clearSelection = mediaDocument.Descendants()
            .Single(element => element.Attribute(xamlName)?.Value == "MediaInboxClearSelectionButton");
        var mediaInboxFooter = mediaDocument.Descendants()
            .Single(element => element.Attribute(xamlName)?.Value == "MediaInboxFooter");
        var batchActionRow = mediaDocument.Descendants()
            .Single(element => element.Attribute(xamlName)?.Value == "MediaInboxBatchActionRow");

        Assert.Contains("SelectionMode=\"Extended\"", media);
        Assert.Contains("SelectionUnit=\"FullRow\"", media);
        Assert.Contains("x:Name=\"MediaInboxBatchActionRow\"", media);
        Assert.Contains(resetColumnWidth.Ancestors(), element => ReferenceEquals(element, mediaInboxFooter));
        Assert.DoesNotContain(resetColumnWidth.Ancestors(), element => ReferenceEquals(element, batchActionRow));
        Assert.Contains(clearSelection.Ancestors(), element => ReferenceEquals(element, mediaInboxFooter));
        Assert.DoesNotContain(clearSelection.Ancestors(), element => ReferenceEquals(element, batchActionRow));
        Assert.Equal("OnResetColumnLayoutClick", resetColumnWidth.Attribute("Click")?.Value);
        Assert.Equal("重置媒体收件箱表格列宽", resetColumnWidth.Attribute("AutomationProperties.Name")?.Value);
        Assert.Contains("x:Name=\"MediaInboxTableFrame\" Style=\"{StaticResource MediaTableFrame}\" Padding=\"14,12,14,12\"", media);
        Assert.Contains("x:Name=\"MediaInboxFooter\" Grid.Row=\"2\" Margin=\"0,10,0,0\"", media);
        Assert.Contains("x:Name=\"MediaFilterPresetRow\" Grid.Row=\"0\"", media);
        Assert.Contains("x:Name=\"MediaInboxAvailabilityBand\" Grid.Row=\"1\"", media);
        Assert.Contains("x:Name=\"MediaInboxSecondaryActions\" Grid.Row=\"3\" VerticalAlignment=\"Center\" Margin=\"0,8,0,0\"", media);
        Assert.Contains("x:Name=\"MediaTabControl\" Grid.Row=\"1\" SelectedIndex=\"{Binding MediaTabIndex, Mode=TwoWay}\" MinWidth=\"0\" MinHeight=\"0\" Margin=\"8,0,8,0\"", media);
        Assert.Contains("<Setter Property=\"Padding\" Value=\"16,8\"/>", media);
        Assert.Contains("Command=\"{Binding AssignInboxMediaBatchCommand}\"", media);
        Assert.Contains("Command=\"{Binding IgnoreInboxMediaBatchCommand}\"", media);
        Assert.Contains("Command=\"{Binding RestoreIgnoredMediaBatchCommand}\"", media);
        Assert.Contains("Command=\"{Binding PreviewMediaClassificationCommand}\"", media);
        Assert.Contains("Command=\"{Binding ApplyMediaClassificationCommand}\"", media);
        Assert.Contains("Command=\"{Binding UndoMediaClassificationCommand}\"", media);
        Assert.Contains("MediaClassificationHistoryItems", media);
        Assert.Contains("SelectedMediaClassificationBatch", media);
        Assert.Contains("Command=\"{Binding RefreshMediaClassificationHistoryCommand}\"", media);
        Assert.Contains("Command=\"{Binding LoadMoreMediaClassificationHistoryCommand}\"", media);
        Assert.Contains("Command=\"{Binding LoadMoreMediaInboxCommand}\"", media);
        Assert.Contains("Command=\"{Binding LoadMoreMediaCommand}\"", media);
        Assert.Contains("MediaInboxLoadedSummary", media);
        Assert.Contains("MediaLoadedSummary", media);
        Assert.Contains("CommandParameter=\"{Binding SelectedItems, ElementName=MediaInboxGrid}\"", media);
        Assert.Contains("MediaInboxModeOptions", media);
        Assert.Contains("ItemsSource=\"{Binding MediaInboxItems}\"", media);
        Assert.Contains("OnMediaInboxSelectionChanged", mediaCode);
        Assert.Contains("OnMediaInboxHistoryClick", mediaCode);
        Assert.Contains("x:Name=\"MediaInboxHistoryButton\"", media);
        Assert.Contains("GetSelectedInboxMedia(value)", commands);
        Assert.Contains("RestoreIgnoredMediaBatchCommand", commands);
        Assert.Contains("PreviewMediaClassificationCommand", commands);
        Assert.Contains("ApplyMediaClassificationCommand", commands);
        Assert.Contains("UndoMediaClassificationCommand", commands);
        Assert.Contains("RefreshMediaClassificationHistoryCommand", commands);
        Assert.Contains("LoadMoreMediaClassificationHistoryCommand", commands);
        Assert.Contains("ProcessInboxBatchAsync", viewModel);
        Assert.Contains("ReassignMediaBatch", messages);
        Assert.Contains("IgnoreMediaBatch", messages);
        Assert.Contains("ListIgnoredMedia", messages);
        Assert.Contains("ListMediaPage", messages);
        Assert.Contains("RestoreIgnoredMediaBatch", messages);
        Assert.Contains("PreviewMediaClassification", messages);
        Assert.Contains("ApplyMediaClassification", messages);
        Assert.Contains("UndoMediaClassification", messages);
        Assert.Contains("ListMediaClassificationHistory", messages);
        Assert.Contains("MediaInboxBatchRequestDto", contracts);
        Assert.Contains("MediaInboxBatchResultDto", contracts);
        Assert.Contains("MediaInboxBatchSize = 500", commands);
    }

    [Fact]
    public void SidebarStatusUsesRealBooleanStatesInsteadOfRawBooleanText()
    {
        var repositoryRoot = FindRepositoryRoot();
        var shell = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "AcrylicProductionShellView.xaml"));

        Assert.Contains("DataTrigger Binding=\"{Binding Snapshot.WorkerHealthy}\" Value=\"True\"", shell);
        Assert.Contains("DataTrigger Binding=\"{Binding Snapshot.LudusaviAvailable}\" Value=\"True\"", shell);
        Assert.Contains("· 正常", shell);
        Assert.Contains("· 可用", shell);
        Assert.Contains("· 不可用", shell);
        Assert.DoesNotContain("Snapshot.WorkerHealthy, StringFormat", shell);
        Assert.DoesNotContain("Snapshot.LudusaviAvailable, StringFormat", shell);
    }

    [Fact]
    public void ExtractedWorkspacesUseGridRootsAndInternalTableScrolling()
    {
        var repositoryRoot = FindRepositoryRoot();
        var viewDirectory = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views");
        var xamlName = XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml");
        foreach (var file in new[]
        {
            "OverviewView.xaml",
            "SaveCenterView.xaml",
            "MediaCenterView.xaml",
            "TaskCenterView.xaml",
            "TrainerCenterView.xaml",
            "MaintenanceView.xaml"
        })
        {
            var text = File.ReadAllText(Path.Combine(viewDirectory, file));
            var root = XDocument.Parse(text);
            var directScrollViewers = root.Root?.Elements()
                .Where(element => element.Name.LocalName == "ScrollViewer")
                .ToList() ?? new List<XElement>();
            if (file == "OverviewView.xaml")
            {
                Assert.Single(directScrollViewers);
                Assert.Equal("OverviewStackScrollSurface", directScrollViewers[0].Attribute(xamlName)?.Value);
            }
            else if (file == "TaskCenterView.xaml")
            {
                Assert.Empty(directScrollViewers);
            }
            else
            {
                Assert.Empty(directScrollViewers);
            }
            Assert.True(root.Descendants().Any(element => element.Name.LocalName == "Grid"), $"{file} must expose a Grid workspace.");
            var namedPageScrollViewers = root.Descendants()
                .Where(element => element.Name.LocalName == "ScrollViewer"
                    && (element.Attribute(xamlName)?.Value.EndsWith("PageScrollViewer", StringComparison.Ordinal) ?? false))
                .ToArray();
            foreach (var pageScrollViewer in namedPageScrollViewers)
                Assert.Equal("{DynamicResource GscPageScrollViewer}", pageScrollViewer.Attribute("Style")?.Value);

            var expectedPageScrollViewer = file switch
            {
                "SaveCenterView.xaml" => "SaveHistoryPageScrollViewer",
                "MediaCenterView.xaml" => "MediaInboxPageScrollViewer",
                "TaskCenterView.xaml" => "TaskPageScrollViewer",
                _ => null
            };
            if (expectedPageScrollViewer != null)
                Assert.Contains(namedPageScrollViewers, element => element.Attribute(xamlName)?.Value == expectedPageScrollViewer);
        }

        var trainer = File.ReadAllText(Path.Combine(viewDirectory, "TrainerCenterView.xaml"));
        var trainerCode = File.ReadAllText(Path.Combine(viewDirectory, "TrainerCenterView.xaml.cs"));
        Assert.Contains("MinHeight\" Value=\"{DynamicResource GscWorkspaceTableMinHeight}\"", trainer);
        Assert.DoesNotContain("Height\" Value=\"{DynamicResource GscListViewportHeight}\"", trainer);
        Assert.Contains("VirtualizingPanel.VirtualizationMode=\"Recycling\"", trainer);
        Assert.Contains("x:Key=\"TrainerTabControl\"", trainer);
        Assert.Contains("BasedOn=\"{StaticResource GscRedesignWorkspaceTabControl}\"", trainer);
        Assert.DoesNotContain("Style=\"{StaticResource LabSegmented}\"", trainer);
        Assert.DoesNotContain("x:Name=\"TrainerPanelHost\"", trainer);
        Assert.Contains("HorizontalAlignment=\"Stretch\" VerticalAlignment=\"Stretch\"", trainer);
        Assert.Contains("x:Name=\"InstalledToolsLayout\"", trainer);
        Assert.Contains("Grid.Column=\"2\" Grid.RowSpan=\"4\"", trainer);
        Assert.Contains("InstalledToolsLayout.ColumnDefinitions[2].Width", trainerCode);
        Assert.Contains("Grid.SetRowSpan(TrainerToolsSettingsScrollViewer", trainerCode);
    }

    [LegacyProductionUiBaselineFact]
    public void NestedWorkspaceScrollChannelsUseSharedPageOrInspectorStyles()
    {
        var repositoryRoot = FindRepositoryRoot();
        var viewDirectory = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views");
        var overview = File.ReadAllText(Path.Combine(viewDirectory, "OverviewView.xaml"));
        var save = File.ReadAllText(Path.Combine(viewDirectory, "SaveCenterView.xaml"));
        var media = File.ReadAllText(Path.Combine(viewDirectory, "MediaCenterView.xaml"));
        var maintenance = File.ReadAllText(Path.Combine(viewDirectory, "MaintenanceView.xaml"));

        Assert.Contains("x:Name=\"OverviewSecondaryScrollViewer\"", overview);
        Assert.DoesNotContain("ScrollViewer x:Name=\"OverviewSecondaryScrollViewer\"", overview);
        Assert.Contains("x:Name=\"OverviewRiskScrollViewer\"", overview);
        Assert.DoesNotContain("ScrollViewer x:Name=\"OverviewRiskScrollViewer\"", overview);
        var overviewCode = File.ReadAllText(Path.Combine(viewDirectory, "OverviewView.xaml.cs"));
        Assert.DoesNotContain("OverviewSecondaryScrollViewer.VerticalScrollBarVisibility", overviewCode);
        Assert.Contains("OverviewStackScrollSurface.VerticalScrollBarVisibility = ScrollBarVisibility.Auto", overviewCode);
        Assert.DoesNotContain("OverviewRiskScrollViewer.VerticalScrollBarVisibility", overviewCode);
        Assert.Contains("<ScrollViewer Style=\"{DynamicResource GscPageScrollViewer}\" VerticalScrollBarVisibility=\"Auto\"", save);
        Assert.Contains("x:Name=\"MediaSourceRulesFrame\"", media);
        Assert.DoesNotContain("MediaSourceRulesPageScroller", media);
        Assert.DoesNotContain("Grid.Row=\"0\" MaxHeight=\"190\"", media);
        Assert.Contains("x:Name=\"MaintenanceDeviceInspectorScrollViewer\" Grid.Row=\"2\" Grid.Column=\"2\" Style=\"{DynamicResource GscInspectorScrollViewer}\"", maintenance);
        Assert.Contains("x:Name=\"MaintenanceDeviceScrollSurface\"", maintenance);
        Assert.Contains("x:Name=\"MaintenanceAuditScrollSurface\"", maintenance);
        Assert.Contains("x:Name=\"MaintenanceProcessScrollSurface\"", maintenance);
        Assert.DoesNotContain("MaintenanceDeviceDecisionScrollViewer", maintenance);
        Assert.DoesNotContain("MaintenanceRemoteRestoreScrollViewer", maintenance);
    }

    [LegacyProductionUiBaselineFact]
    public void CommonWindowSizesKeepPrimaryOverviewAndTableContentReachable()
    {
        var repositoryRoot = FindRepositoryRoot();
        var viewDirectory = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views");
        var overviewPath = Path.Combine(viewDirectory, "OverviewView.xaml");
        var overview = File.ReadAllText(overviewPath);
        var overviewCode = File.ReadAllText(overviewPath + ".cs");
        var media = File.ReadAllText(Path.Combine(viewDirectory, "MediaCenterView.xaml"));
        var mediaCode = File.ReadAllText(Path.Combine(viewDirectory, "MediaCenterView.xaml.cs"));
        var maintenance = File.ReadAllText(Path.Combine(viewDirectory, "MaintenanceView.xaml"));
        var maintenanceCode = File.ReadAllText(Path.Combine(viewDirectory, "MaintenanceView.xaml.cs"));
        var gate = File.ReadAllText(Path.Combine(repositoryRoot, "docs", "design", "UI_CHANGE_GATE.md"));
        var xamlName = XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml");

        Assert.Contains("x:Name=\"OverviewPrimaryScrollSurface\"", overview);
        Assert.Contains("x:Name=\"OverviewStackScrollSurface\"", overview);
        Assert.Contains("x:Name=\"OverviewPrimaryLayoutRow\"", overview);
        Assert.DoesNotContain("OverviewPrimaryScrollSurface.VerticalScrollBarVisibility", overviewCode);
        Assert.DoesNotContain("ScrollViewer x:Name=\"OverviewPrimaryScrollSurface\"", overview);
        Assert.Contains("OverviewStackScrollSurface.VerticalScrollBarVisibility = ScrollBarVisibility.Auto", overviewCode);
        Assert.Contains("OverviewPrimaryLayoutRow.Height = stack", overviewCode);
        Assert.DoesNotContain("OverviewActivityList.MaxHeight", overviewCode);
        Assert.Contains("OverviewActivityTimelineList.Tag = compactActivity ? \"Compact\" : \"Wide\"", overviewCode);
        Assert.DoesNotContain("OverviewActivityHeaderRow", overview);
        Assert.DoesNotContain("OverviewActivityHeaderRow", overviewCode);

        var overviewDocument = XDocument.Parse(overview);
        var activity = overviewDocument.Descendants().Single(element =>
            element.Name.LocalName == "ListBox" && element.Attribute(xamlName)?.Value == "OverviewActivityList");
        Assert.Contains(activity.Ancestors(), ancestor =>
            ancestor.Attribute(xamlName)?.Value == "OverviewPrimaryScrollSurface");

        Assert.Contains("x:Name=\"MediaInboxScrollSurface\"", media);
        Assert.Contains("x:Name=\"MediaCurrentScrollSurface\"", media);
        Assert.Contains("Tag=\"FiniteViewport\"", media);
        Assert.DoesNotContain("tableViewportHeight", mediaCode);
        Assert.Contains("MediaInboxGrid.Height = double.NaN", mediaCode);
        Assert.Contains("MediaInboxGrid.MaxHeight = double.PositiveInfinity", mediaCode);
        Assert.Contains("MediaGrid.Height = double.NaN", mediaCode);
        Assert.Contains("MediaGrid.MaxHeight = double.PositiveInfinity", mediaCode);

        Assert.Contains("x:Name=\"MaintenanceDiagnosticsScrollSurface\"", maintenance);
        Assert.Contains("x:Name=\"MaintenanceDeviceScrollSurface\"", maintenance);
        Assert.Contains("x:Name=\"MaintenanceAuditScrollSurface\"", maintenance);
        Assert.Contains("x:Name=\"MaintenanceProcessScrollSurface\"", maintenance);
        Assert.Contains("TableDensityPolicy.CalculateMinimumGridHeight(this)", maintenanceCode);
        Assert.Contains("MaintenanceAuditLogGrid.MinHeight = tableMinHeight", maintenanceCode);
        Assert.DoesNotContain("tableViewportHeight", maintenanceCode);
        Assert.Contains("FindingsGrid.Height = double.NaN", maintenanceCode);
        Assert.Contains("FindingsGrid.MaxHeight = double.PositiveInfinity", maintenanceCode);
        Assert.Contains("MaintenanceDeviceGrid.Height = double.NaN", maintenanceCode);
        Assert.Contains("MaintenanceDeviceGrid.MaxHeight = double.PositiveInfinity", maintenanceCode);
        Assert.Contains("MaintenanceAuditFindingsGrid.Height = double.NaN", maintenanceCode);
        Assert.Contains("MaintenanceAuditFindingsGrid.MaxHeight = double.PositiveInfinity", maintenanceCode);
        Assert.Contains("MaintenanceProcessGrid.Height = double.NaN", maintenanceCode);
        Assert.Contains("MaintenanceProcessGrid.MaxHeight = double.PositiveInfinity", maintenanceCode);
        Assert.Contains("MaintenanceDiagnosticsScrollSurface", maintenanceCode + maintenance);

        Assert.Contains("1080p", gate);
        Assert.Contains("2K/1440p", gate);
        Assert.Contains("4K/2160p", gate);
        Assert.Contains("约四行可读内容", gate);
    }

    [Fact]
    public void DataGridsUseItemScrollUnitAndStableRowWithoutDiagnosticClip()
    {
        var repositoryRoot = FindRepositoryRoot();
        var theme = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "WpfUiProduction.xaml"));
        var redesign = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "Redesign.xaml"));
        Assert.Contains("VirtualizingPanel.ScrollUnit\" Value=\"Item\"", theme);
        Assert.Contains("VirtualizingPanel.IsVirtualizing\" Value=\"True\"", theme);
        Assert.Contains("VirtualizingPanel.VirtualizationMode\" Value=\"Recycling\"", theme);
        Assert.Contains("EnableRowVirtualization\" Value=\"True\"", theme);
        Assert.Contains("EnableColumnVirtualization\" Value=\"True\"", theme);
        Assert.Contains("x:Key=\"GscRedesignWorkspaceDataGrid\"", redesign);
        Assert.Contains("VirtualizingPanel.ScrollUnit\" Value=\"Item\"", redesign);

        var viewDirectory = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views");
        var save = File.ReadAllText(Path.Combine(viewDirectory, "SaveCenterView.xaml"));
        var task = File.ReadAllText(Path.Combine(viewDirectory, "TaskCenterView.xaml"));
        var maintenance = File.ReadAllText(Path.Combine(viewDirectory, "MaintenanceView.xaml"));
        Assert.Contains("BasedOn=\"{StaticResource GscRedesignWorkspaceDataGrid}\"", save);
        Assert.Contains("BasedOn=\"{StaticResource GscRedesignWorkspaceDataGrid}\"", task);
        Assert.Contains("BasedOn=\"{StaticResource GscRedesignWorkspaceDataGrid}\"", maintenance);

        var maintenanceCode = File.ReadAllText(Path.Combine(viewDirectory, "MaintenanceView.xaml.cs"));
        var taskCode = File.ReadAllText(Path.Combine(viewDirectory, "TaskCenterView.xaml.cs"));
        Assert.Contains("FindingsGrid.Height = double.NaN;", maintenanceCode);
        Assert.Contains("MaintenanceDeviceGrid.Height = double.NaN;", maintenanceCode);
        Assert.Contains("MaintenanceAuditFindingsGrid.Height = double.NaN;", maintenanceCode);
        Assert.Contains("MaintenanceProcessGrid.Height = double.NaN;", maintenanceCode);
        Assert.Contains("TaskGrid.Height = double.NaN;", taskCode);
        Assert.DoesNotContain("MaintenanceDiagnosticSummaryGrid.MinHeight =", maintenanceCode);
        Assert.DoesNotContain("MaintenanceDiagnosticSummaryGrid.MaxHeight =", maintenanceCode);
        Assert.DoesNotContain("MaintenanceDiagnosticSummaryGrid\" Grid.Row=\"1\" Grid.Column=\"0\" Grid.ColumnSpan=\"3\" Style=\"{DynamicResource GscRedesignSubCard}\" Padding=\"12\" Margin=\"0,10,0,0\" ClipToBounds=\"True\"", maintenance);
    }

    [Fact]
    public void TaskGridUsesTheSharedViewportWithoutFixedBottomCompensation()
    {
        var repositoryRoot = FindRepositoryRoot();
        var task = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "TaskCenterView.xaml"));
        var harness = File.ReadAllText(Path.Combine(repositoryRoot, "tests", "GameSaveCenter.RenderHarness", "Program.cs"));

        Assert.DoesNotContain("<Setter Property=\"Padding\" Value=\"0,0,0,12\"/>", task);
        Assert.Contains("<Setter Property=\"ScrollViewer.HorizontalScrollBarVisibility\" Value=\"Auto\"/>", task);
        Assert.Contains("<Setter Property=\"VirtualizingPanel.ScrollUnit\" Value=\"Item\"/>", task);
        Assert.Contains("<Setter Property=\"ScrollViewer.CanContentScroll\" Value=\"True\"/>", task);
        Assert.DoesNotContain("<Setter Property=\"infra:DataGridStarFill.Enabled\" Value=\"False\"/>", task);
        Assert.Contains("FakeDashboardData(500)", harness);
        Assert.Contains("gridName is \"MediaInboxGrid\" or \"TaskGrid\"", harness);
        Assert.Contains("bottom last row is under horizontal scrollbar", harness);
    }

    [Fact]
    public void SaveAndTrainerStackedInspectorsReserveAReadableListViewport()
    {
        var repositoryRoot = FindRepositoryRoot();
        var viewDirectory = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views");
        var save = File.ReadAllText(Path.Combine(viewDirectory, "SaveCenterView.xaml"));
        var saveCode = File.ReadAllText(Path.Combine(viewDirectory, "SaveCenterView.xaml.cs"));
        var trainer = File.ReadAllText(Path.Combine(viewDirectory, "TrainerCenterView.xaml"));
        var trainerCode = File.ReadAllText(Path.Combine(viewDirectory, "TrainerCenterView.xaml.cs"));

        Assert.Contains("x:Name=\"SaveHistoryGrid\"", save);
        Assert.Contains("x:Name=\"SaveCandidateGrid\"", save);
        Assert.Contains("x:Name=\"SaveHistoryCompactDetailsButton\"", save);
        Assert.Contains("ToolTip=\"{Binding RestoreAvailabilityHint, Mode=OneWay}\"", save);
        Assert.Contains("x:Name=\"SaveHistoryRestoreAvailabilityHint\"", save);
        Assert.Contains("x:Name=\"SaveHistoryInspectorAvailabilityHint\"", save);
        Assert.Contains("x:Name=\"SaveLoadDetailsButton\" Style=\"{DynamicResource GscIconOnlyToolbarButton}\"", save);
        Assert.Contains("TableDensityPolicy.CalculateMinimumGridHeight(this)", saveCode);
        Assert.Contains("SaveHistoryGrid.MinHeight = tableMinHeight", saveCode);
        Assert.Contains("SaveCandidateGrid.MinHeight = tableMinHeight", saveCode);
        Assert.Contains("SaveHistoryGrid.Height = tableViewportHeight", saveCode);
        Assert.Contains("SaveCandidateGrid.Height = candidateTableViewportHeight", saveCode);
        Assert.DoesNotContain("SaveHistoryLayout.Height =", saveCode);
        Assert.DoesNotContain("SaveCandidatePageSurface.Height =", saveCode);
        Assert.Contains("SaveHistoryGrid.MaxHeight = tableViewportHeight", saveCode);
        Assert.Contains("SaveCandidateGrid.MaxHeight = candidateTableViewportHeight", saveCode);
        Assert.DoesNotContain("Math.Min(560d, historyTableBudget)", saveCode);
        Assert.Contains("height > 0", saveCode);
        Assert.Contains("x:Name=\"SaveHistorySummaryCard\" Grid.Row=\"0\" Style=\"{StaticResource SaveHistoryHeaderSurface}\" Margin=\"0,0,0,8\"", save);
        Assert.Contains("x:Name=\"SaveHistorySummaryActions\" Grid.Row=\"1\" VerticalAlignment=\"Top\" HorizontalAlignment=\"Stretch\" Margin=\"0,12,0,0\"", save);
        // The 12-DIP action gap aligns to the shared 12-DIP spacing step while staying below the 14-DIP section gap.
        Assert.Contains("historyActionRowGap.SetRowGap(ResponsiveLayoutCoordinator.CompactActionRowGap)", saveCode);
        Assert.Contains("SaveHistoryRestoreAvailabilityHint.Visibility = compact", saveCode);
        Assert.Contains("SaveHistoryInspectorAvailabilityHint.Visibility = compact", saveCode);
        Assert.Contains("Math.Min(220, Math.Max(0, pageViewportHeight * 0.30))", saveCode);
        Assert.Contains("pageViewportHeight * 0.30", saveCode);

        Assert.Contains("x:Name=\"TrainerToolsTable\"", trainer);
        Assert.Contains("x:Name=\"TrainerCatalogResultsPanel\"", trainer);
        Assert.Contains("x:Name=\"TrainerCatalogReleasesPanel\"", trainer);
        Assert.Contains("MinHeight=\"{DynamicResource GscTableRowHeight}\"", trainer);
        Assert.Contains("TrainerToolsTable.MinHeight = tableMinHeight", trainerCode);
        Assert.Contains("TrainerCatalogReleasesPanel.MinHeight = tableMinHeight", trainerCode);
        Assert.Contains("installedHeight - tableMinHeight - 72", trainerCode);
        Assert.Contains("releasesHeight - tableMinHeight - 10", trainerCode);
        Assert.Contains("VirtualizingPanel.VirtualizationMode=\"Recycling\"", trainer);
    }

    [LegacyProductionUiBaselineFact]
    public void TaskStackedInspectorReservesTheDemoQueueViewport()
    {
        var repositoryRoot = FindRepositoryRoot();
        var viewDirectory = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views");
        var task = File.ReadAllText(Path.Combine(viewDirectory, "TaskCenterView.xaml"));
        var taskCode = File.ReadAllText(Path.Combine(viewDirectory, "TaskCenterView.xaml.cs"));

        Assert.Contains("x:Name=\"TaskQueuePanel\"", task);
        Assert.Contains("x:Name=\"TaskGrid\"", task);
        Assert.Contains("x:Name=\"TaskPageScrollSurface\"", task);
        Assert.Contains("Grid x:Name=\"TaskPageScrollSurface\"", task);
        Assert.DoesNotContain("ScrollViewer x:Name=\"TaskPageScrollSurface\"", task);
        Assert.Contains("x:Name=\"TaskPageScrollViewer\"", task);
        Assert.Contains("TaskGrid.MinHeight = tableMinHeight", taskCode);
        Assert.Contains("TaskGrid.Height = double.NaN", taskCode);
        Assert.Contains("TaskGrid.MaxHeight = double.PositiveInfinity", taskCode);
        Assert.Contains("TaskPageScrollSurface.Height = pageContentHeight;", taskCode);
        Assert.Contains("TaskWorkspaceLayout.Height = pageContentHeight;", taskCode);
        Assert.Contains("height > 0", taskCode);
        Assert.Contains("const double compactInspectorMaxHeight = 136d", taskCode);
        Assert.Contains("? compactInspectorMaxHeight", taskCode);
        Assert.Contains("TaskDetailScrollViewer.MaxHeight = showInspector", taskCode);
        Assert.Contains("EnableRowVirtualization\" Value=\"True\"", task);
    }

    [Fact]
    public void UiFilterSelectionRestoresOnlyEmptySelections()
    {
        Exception? exception = null;
        var thread = new Thread(() =>
        {
            try
            {
                var combo = new ComboBox();
                combo.Items.Add("全部");
                combo.Items.Add("失败");

                combo.SelectedItem = "失败";
                GameSaveCenter.Playnite.Infrastructure.UiFilterSelection.RestoreDefault(combo, "全部");
                Assert.Equal("失败", combo.SelectedItem);

                combo.SelectedItem = null;
                GameSaveCenter.Playnite.Infrastructure.UiFilterSelection.RestoreDefault(combo, "全部");
                Assert.Equal("全部", combo.SelectedItem);
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(exception);
    }

    [Fact]
    public void UiFilterSelectionRepairsAValidButStaleSelection()
    {
        Exception? exception = null;
        var thread = new Thread(() =>
        {
            try
            {
                var combo = new ComboBox();
                combo.Items.Add("全部");
                combo.Items.Add("已安装");
                combo.Items.Add("已匹配");

                combo.SelectedItem = "全部";
                GameSaveCenter.Playnite.Infrastructure.UiFilterSelection.Synchronize(combo, "已安装");
                Assert.Equal("已安装", combo.SelectedItem);

                GameSaveCenter.Playnite.Infrastructure.UiFilterSelection.Synchronize(combo, "全部");
                Assert.Equal("全部", combo.SelectedItem);
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(exception);
    }

    [Fact]
    public void SettingsAndSidebarUseTheSharedPageScrollChannel()
    {
        var repositoryRoot = FindRepositoryRoot();
        var settings = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Settings", "GameSaveCenterSettingsView.xaml"));
        var dashboard = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml"));

        Assert.Contains("x:Name=\"SettingsSectionTabs\"", settings);
        Assert.Contains("x:Name=\"SidebarNavigationScrollViewer\"", dashboard);
        Assert.Contains("Style=\"{DynamicResource GscPageScrollViewer}\"", dashboard);
        var redesign = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "Redesign.xaml"));
        Assert.Contains("x:Name=\"SettingsScroller\"", redesign);
        Assert.Contains("Style=\"{DynamicResource GscPageScrollViewer}\"", redesign);
        Assert.Contains("VerticalScrollBarVisibility=\"Auto\"", redesign);
        Assert.Contains("HorizontalScrollBarVisibility=\"Disabled\"", redesign);
    }

    [Fact]
    public void DashboardUsesSidebarAsTheOnlyWorkspaceSwitcher()
    {
        var repositoryRoot = FindRepositoryRoot();
        var dashboard = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml"));
        var dashboardCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml.cs"));
        var productionShell = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "AcrylicProductionShellView.xaml"));

        Assert.Contains("x:Name=\"ProductionShellView\"", dashboard);
        Assert.Contains("ProductionShellView.Attach(viewModel)", dashboardCode);
        Assert.Contains("x:Name=\"PageHost\"", productionShell);
        Assert.Contains("x:Name=\"NavOverview\"", productionShell);
        Assert.Contains("x:Name=\"NavMaintenance\"", productionShell);
        Assert.Contains("x:Name=\"NavSettings\"", productionShell);
        Assert.DoesNotContain("ShellUtilitySurface", productionShell);
        Assert.DoesNotContain("ThemeModeFollowButton", productionShell);
        Assert.DoesNotContain("ThemeModeLightButton", productionShell);
        Assert.DoesNotContain("ThemeModeDarkButton", productionShell);
        Assert.Contains("x:Name=\"HeaderSurface\" Grid.Row=\"0\"", productionShell);
        Assert.Contains("SettingsRequested = () => plugin.PlayniteApi.MainView.OpenPluginSettings(plugin.Id)", dashboardCode);
        Assert.DoesNotContain("ThemeModeRequested", dashboardCode);
        Assert.DoesNotContain("SetThemeMode", dashboardCode);
        Assert.DoesNotContain("Visibility=\"Visible\"", productionShell);
    }

    [LegacyProductionUiBaselineFact]
    public void CompactLayoutsKeepSummaryInformationAndUseThePageScroller()
    {
        var repositoryRoot = FindRepositoryRoot();
        var productionShell = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "AcrylicProductionShellView.xaml.cs"));
        var productionShellMarkup = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "AcrylicProductionShellView.xaml"));
        var overview = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "OverviewView.xaml"));

        Assert.Contains("var compact = layout.IsCompactShellHeader", productionShell);
        Assert.Contains("HeaderRow.Height = compact ? GridLength.Auto", productionShell);
        Assert.Contains("Grid.SetRow(HeaderActionsPanel, 0);", productionShell);
        Assert.Contains("PageSubtitleText.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;", productionShell);
        Assert.Contains("HeaderActionsRow.Height = new GridLength(0);", productionShell);
        Assert.Contains("<WrapPanel x:Name=\"HeaderActionsPanel\"", productionShellMarkup);
        Assert.Contains("ApplyResponsiveLayout(effectiveWidth, effectiveHeight);", productionShell);
        Assert.Contains("view.ApplyResponsiveColumns(layout.OverviewUsesStackedColumns)", productionShell);
        Assert.Contains("Style=\"{DynamicResource GscPageScrollViewer}\"", productionShellMarkup);
        Assert.Contains("VerticalScrollBarVisibility=\"Auto\"", productionShellMarkup);
        Assert.Contains("最近活动", overview);
        Assert.Contains("全局活动", overview);
        Assert.Contains("风险与提醒", overview);
    }

    [Fact]
    public void SafeFallbackUsesSystemThemeResourcesInsteadOfHardCodedDarkColors()
    {
        var repositoryRoot = FindRepositoryRoot();
        var safeView = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "SafeViewFactory.cs"));

        Assert.Contains("SystemColors.WindowTextBrush", safeView);
        Assert.Contains("SystemColors.GrayTextBrush", safeView);
        Assert.Contains("SystemColors.WindowBrush", safeView);
        Assert.DoesNotContain("Brushes.White", safeView);
        Assert.DoesNotContain("Color.FromRgb(28, 30, 38)", safeView);
    }

    [Theory]
    [InlineData(GameSaveCenterThemeMode.Light)]
    [InlineData(GameSaveCenterThemeMode.Dark)]
    public void ContextActionsKeepReadableSemanticDisabledChromeAcrossDerivedStyles(GameSaveCenterThemeMode mode)
    {
        Exception? exception = null;
        var controlOpacities = new double[3];
        var chromeOpacities = new double[3];
        var controlForegroundColors = new Color[3];
        var enabledHeights = new double[3];
        var disabledHeights = new double[3];
        var labelColors = new Color[3];
        var chromeBackgroundColors = new Color[3];
        var chromeBorderColors = new Color[3];
        var explanationColor = Colors.Transparent;
        var minimumLabelContrast = double.MaxValue;
        var expectedDisabledTextColor = Colors.Transparent;
        var expectedControlFillColor = Colors.Transparent;
        var expectedControlStrokeColor = Colors.Transparent;

        var thread = new Thread(() =>
        {
            Window? window = null;
            try
            {
                var resources = (ResourceDictionary)XamlReader.Parse(@"
<ResourceDictionary xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
                    xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml""><ResourceDictionary.MergedDictionaries>
    <ResourceDictionary Source=""/GameSaveCenter.Playnite;component/Themes/DesignTokens.xaml""/>
    <ResourceDictionary Source=""/GameSaveCenter.Playnite;component/Themes/WpfUiProduction.xaml""/>
</ResourceDictionary.MergedDictionaries></ResourceDictionary>");

                var host = new StackPanel { Width = 420, Resources = resources };
                var palette = AdaptiveThemePaletteFactory.Create(host, true, 50, mode);
                AdaptiveThemePaletteFactory.ApplyRuntimeThemeResources(resources, palette, true, true);
                expectedDisabledTextColor = ((SolidColorBrush)resources["GscDisabledTextBrush"]).Color;
                expectedControlFillColor = ((SolidColorBrush)resources["GscControlFillBrush"]).Color;
                expectedControlStrokeColor = ((SolidColorBrush)resources["GscControlStrokeBrush"]).Color;

                var styles = new[]
                {
                    "GscWpfUiContextButton",
                    "GscWpfUiRemoteRestoreButton",
                    "GscWpfUiMediaBatchButton"
                };
                var labels = new[] { "撤销最近恢复", "1 · 下载到隔离区并校验", "收藏所选" };
                var buttons = styles.Select((styleKey, index) =>
                {
                    var content = new StackPanel { Orientation = Orientation.Horizontal };
                    content.Children.Add(new TextBlock
                    {
                        Text = "✓",
                        Foreground = new SolidColorBrush(palette.Accent),
                        Margin = new Thickness(0, 0, 6, 0)
                    });
                    content.Children.Add(new TextBlock
                    {
                        Text = labels[index]
                    });

                    return new GameSaveCenter.Playnite.Controls.Button
                    {
                        Style = Assert.IsType<Style>(resources[styleKey]),
                        Content = content,
                        ContentTemplate = null,
                        IsEnabled = false
                    };
                }).ToArray();
                foreach (var button in buttons)
                    host.Children.Add(button);

                var explanation = new TextBlock
                {
                    Text = "禁用操作仍保留位置，重新选择对象后可继续。",
                    Foreground = (Brush)resources["GscSecondaryTextBrush"],
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 8, 0, 0)
                };
                host.Children.Add(explanation);

                window = new Window
                {
                    Width = 420,
                    Height = 220,
                    WindowStyle = WindowStyle.None,
                    ShowInTaskbar = false,
                    ShowActivated = false,
                    Opacity = 0.01,
                    Background = new SolidColorBrush(palette.Background),
                    Resources = resources,
                    Content = host
                };
                window.Show();
                window.UpdateLayout();

                for (var index = 0; index < buttons.Length; index++)
                {
                    var button = buttons[index];
                    button.IsEnabled = true;
                    window.UpdateLayout();
                    enabledHeights[index] = button.ActualHeight;
                    button.IsEnabled = false;
                    window.UpdateLayout();
                    disabledHeights[index] = button.ActualHeight;
                    button.ApplyTemplate();

                    controlOpacities[index] = button.Opacity;
                    controlForegroundColors[index] = ((SolidColorBrush)button.Foreground).Color;
                    var chrome = Assert.IsType<Border>(button.Template.FindName("ButtonChrome", button));
                    chromeOpacities[index] = chrome.Opacity;
                    chromeBackgroundColors[index] = ((SolidColorBrush)chrome.Background).Color;
                    chromeBorderColors[index] = ((SolidColorBrush)chrome.BorderBrush).Color;
                    var label = Assert.Single(((StackPanel)button.Content).Children.OfType<TextBlock>(), text => text.Text == labels[index]);
                    labelColors[index] = ((SolidColorBrush)label.Foreground).Color;
                }

                explanationColor = ((SolidColorBrush)explanation.Foreground).Color;
                var glass = Assert.IsType<LinearGradientBrush>(resources["GscButtonGlassBrush"]);
                minimumLabelContrast = AdaptiveThemePaletteContrastGuard.MeasureGradientTextContrast(
                    "context-disabled",
                    labelColors[0],
                    palette.Background,
                    glass.GradientStops,
                    Colors.Transparent,
                    Colors.Transparent,
                    1.0,
                    3.0).Min(measurement => measurement.Actual);
            }
            catch (Exception caught)
            {
                exception = caught;
            }
            finally
            {
                window?.Close();
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
        Assert.All(controlOpacities, opacity => Assert.Equal(1d, opacity, 3));
        Assert.All(chromeOpacities, opacity => Assert.Equal(1d, opacity, 3));
        Assert.All(chromeBackgroundColors, color => Assert.Equal(expectedControlFillColor, color));
        Assert.All(chromeBorderColors, color => Assert.Equal(expectedControlStrokeColor, color));
        Assert.Equal(new[] { 1, 1, 1 }, enabledHeights.Zip(disabledHeights, (enabled, disabled) => Math.Abs(enabled - disabled) < 0.01 ? 1 : 0));
        Assert.All(controlForegroundColors, color => Assert.Equal(expectedDisabledTextColor, color));
        Assert.All(labelColors, color => Assert.NotEqual(Colors.Transparent, color));
        Assert.NotEqual(Colors.Transparent, explanationColor);
        Assert.True(minimumLabelContrast >= 3.0, $"Disabled context label contrast fell below 3.0: {minimumLabelContrast:0.###}.");

        var repositoryRoot = FindRepositoryRoot();
        var saveCenter = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "SaveCenterView.xaml"));
        var mediaCenter = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MediaCenterView.xaml"));
        var maintenance = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MaintenanceView.xaml"));
        var production = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "WpfUiProduction.xaml"));
        Assert.Contains("GscWpfUiContextButton", saveCenter);
        Assert.Contains("GscWpfUiContextButton", mediaCenter);
        Assert.Contains("GscWpfUiRemoteRestoreButton", maintenance);
        Assert.Contains("GscWpfUiMediaBatchButton", mediaCenter);
        var contextStyleStart = production.IndexOf("x:Key=\"GscWpfUiContextButton\"", StringComparison.Ordinal);
        Assert.True(contextStyleStart >= 0);
        var contextStyle = production.Substring(contextStyleStart, Math.Min(900, production.Length - contextStyleStart));
        Assert.DoesNotContain("<Setter Property=\"Opacity\" Value=\"0.48\"/>", contextStyle);
        Assert.DoesNotContain("<Setter Property=\"Visibility\" Value=\"Collapsed\"/>", contextStyle);
        Assert.Contains("<Setter TargetName=\"ButtonChrome\" Property=\"Opacity\" Value=\"1\"/>", production);
        Assert.Contains("<Setter TargetName=\"ButtonChrome\" Property=\"Background\" Value=\"{DynamicResource GscControlFillBrush}\"/>", production);
        Assert.Contains("<Setter TargetName=\"ButtonChrome\" Property=\"BorderBrush\" Value=\"{DynamicResource GscControlStrokeBrush}\"/>", production);
        Assert.Contains("<Setter Property=\"Foreground\" Value=\"{DynamicResource GscDisabledTextBrush}\"/>", production);
    }

    private static T? FindVisualDescendant<T>(DependencyObject root) where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is T match)
                return match;

            var descendant = FindVisualDescendant<T>(child);
            if (descendant != null)
                return descendant;
        }

        return null;
    }

    [LegacyProductionUiBaselineFact]
    public void DiagnosticInspectorKeepsLongContentScrollableAndOwnsNoDeadRightColumn()
    {
        var repositoryRoot = FindRepositoryRoot();
        var maintenancePath = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MaintenanceView.xaml");
        var maintenanceText = File.ReadAllText(maintenancePath);
        var maintenance = XDocument.Parse(maintenanceText);
        var inspector = maintenance.Descendants().Single(element =>
            element.Name.LocalName == "ScrollViewer" &&
            element.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value == "MaintenanceDiagnosticsInspector");

        // The diagnostics detail inspector mirrors the approved audit reading card:
        // title / detail / suggested action with an info band, collapsed until a
        // finding is selected so no fixed empty right column remains.
        Assert.DoesNotContain(inspector.Descendants(), element => element.Name.LocalName == "Expander");
        Assert.DoesNotContain("x:Name=\"MaintenanceDiagnosticDetails\"", maintenanceText);
        Assert.Equal("Auto", inspector.Attribute("VerticalScrollBarVisibility")?.Value);
        Assert.Equal("Disabled", inspector.Attribute("HorizontalScrollBarVisibility")?.Value);
        Assert.Contains("Text=\"诊断详情\" Style=\"{DynamicResource GscSectionTitleStyle}\"", maintenanceText);
        Assert.Contains("SelectedFinding.SuggestedAction, TargetNullValue=暂无建议处理方式", maintenanceText);

        // The full diagnostic summary left the inspector and lives in a full-width
        // strip with both scrollbars enabled for long worker output.
        var summary = maintenance.Descendants().Single(element =>
            element.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value == "MaintenanceDiagnosticSummaryGrid");
        var textBox = summary.Descendants().Single(element => element.Name.LocalName == "TextBox");
        Assert.Equal("Auto", textBox.Attribute("VerticalScrollBarVisibility")?.Value);
        Assert.Equal("Auto", textBox.Attribute("HorizontalScrollBarVisibility")?.Value);
        Assert.Equal("Consolas", textBox.Attribute("FontFamily")?.Value);
        Assert.Equal("NoWrap", textBox.Attribute("TextWrapping")?.Value);
    }

    [Fact]
    public void MaintenanceAuditUsesDemoInspectorAndInternalAuditViewport()
    {
        var repositoryRoot = FindRepositoryRoot();
        var maintenancePath = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MaintenanceView.xaml");
        var maintenanceText = File.ReadAllText(maintenancePath);
        var maintenance = XDocument.Parse(maintenanceText);
        var auditSurface = maintenance.Descendants().Single(element =>
            element.Name.LocalName == "Grid" &&
            element.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value == "MaintenanceAuditScrollSurface");
        Assert.NotNull(auditSurface);
        Assert.Contains("Header=\"发现的问题\"", maintenanceText);
        Assert.Contains("Header=\"审计记录\"", maintenanceText);
        Assert.Contains("Style=\"{StaticResource GscInternalTabControl}\"", maintenanceText);
        var xamlName = XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml");
        Assert.Contains(maintenance.Descendants(), element => (string?)element.Attribute(xamlName) == "MaintenanceAuditLayout");
        Assert.Contains(maintenance.Descendants(), element => (string?)element.Attribute(xamlName) == "MaintenanceAuditInspector");
        var findingsGrid = Assert.Single(maintenance.Descendants(), element =>
            element.Name.LocalName == "DataGrid" && (string?)element.Attribute(xamlName) == "MaintenanceAuditFindingsGrid");
        var logGrid = Assert.Single(maintenance.Descendants(), element =>
            element.Name.LocalName == "DataGrid" && (string?)element.Attribute(xamlName) == "MaintenanceAuditLogGrid");
        Assert.Equal("{StaticResource MaintenanceDataGrid}", (string?)findingsGrid.Attribute("Style"));
        Assert.Equal("{StaticResource MaintenanceDataGrid}", (string?)logGrid.Attribute("Style"));
        var auditInspector = maintenance.Descendants().Single(element =>
            element.Name.LocalName == "ScrollViewer" && element.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value == "MaintenanceAuditInspector");
        Assert.Equal("Auto", auditInspector.Attribute("VerticalScrollBarVisibility")?.Value);
        Assert.Equal("Disabled", auditInspector.Attribute("HorizontalScrollBarVisibility")?.Value);
        Assert.Null(auditInspector.Attribute("MaxHeight"));
        var maintenanceCode = File.ReadAllText(maintenancePath + ".cs");
        Assert.Contains("TableDensityPolicy.CalculateMinimumGridHeight(this)", maintenanceCode);
        Assert.Contains("MaintenanceAuditFindingsGrid.MinHeight = tableMinHeight", maintenanceCode);
        Assert.Contains("MaintenanceAuditFindingsGrid.Height = double.NaN", maintenanceCode);
        Assert.Contains("MaintenanceAuditFindingsGrid.MaxHeight = double.PositiveInfinity", maintenanceCode);
        Assert.Contains("var auditAvailableHeight", maintenanceCode);
        Assert.DoesNotContain("MaintenanceAuditLayout.RowDefinitions[2].ActualHeight", maintenanceCode);
        Assert.Contains("var auditInspectorHeight", maintenanceCode);
        Assert.Contains("MaintenanceAuditInspector.MaxHeight = showAuditInspector && stackAudit ? auditInspectorHeight : double.PositiveInfinity", maintenanceCode);
        Assert.Contains("MaintenanceAuditLogGrid.MinHeight = tableMinHeight", maintenanceCode);
        Assert.Contains("MaintenanceAuditLogGrid.MaxHeight = double.PositiveInfinity", maintenanceCode);
        Assert.DoesNotContain("Height=\"{DynamicResource GscTableViewportHeight}\"", maintenanceText);
    }

    [LegacyProductionUiBaselineFact]
    public void MaintenanceAuditTableSpansFullWidthUntilAFindingIsSelected()
    {
        var repositoryRoot = FindRepositoryRoot();
        var maintenancePath = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MaintenanceView.xaml");
        var maintenanceText = File.ReadAllText(maintenancePath);
        var maintenance = XDocument.Parse(maintenanceText);

        // The findings table expands over the inspector column while nothing is selected,
        // and the detail inspector collapses so no fixed empty right column remains.
        Assert.Contains("x:Name=\"MaintenanceAuditFindingsTable\"", maintenanceText);
        Assert.Contains("<DataTrigger Binding=\"{Binding SelectedFinding}\" Value=\"{x:Null}\">", maintenanceText);
        Assert.Contains("<Setter Property=\"Grid.ColumnSpan\" Value=\"3\"/>", maintenanceText);
        Assert.Contains("<Setter Property=\"Visibility\" Value=\"Collapsed\"/>", maintenanceText);
        Assert.Contains("<Setter Property=\"Visibility\" Value=\"Visible\"/>", maintenanceText);

        // The audit log now lives on its own secondary tab and is the only main grid
        // visible when that tab is selected.
        var auditInspector = maintenance.Descendants().Single(element =>
            element.Name.LocalName == "ScrollViewer" && element.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value == "MaintenanceAuditInspector");
        Assert.DoesNotContain(auditInspector.Descendants(), element =>
            element.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value == "MaintenanceAuditLogGrid");
        var auditLog = maintenance.Descendants().Single(element =>
            element.Name.LocalName == "DataGrid" && element.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value == "MaintenanceAuditLogGrid");
        Assert.Contains(auditLog.Ancestors(), ancestor =>
            ancestor.Name.LocalName == "TabItem" && ancestor.Attribute("Header")?.Value == "审计记录");
        Assert.DoesNotContain(auditLog.Ancestors(), ancestor =>
            ancestor.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value == "MaintenanceAuditLayout");
        Assert.Contains("MaintenanceAuditLogGrid.MinHeight = tableMinHeight", File.ReadAllText(maintenancePath + ".cs"));
    }

    [LegacyProductionUiBaselineFact]
    public void MaintenanceDiagnosticsTableSpansFullWidthUntilAFindingIsSelected()
    {
        var repositoryRoot = FindRepositoryRoot();
        var maintenancePath = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MaintenanceView.xaml");
        var maintenanceText = File.ReadAllText(maintenancePath);
        var maintenance = XDocument.Parse(maintenanceText);

        // The findings table expands over the inspector column while nothing is
        // selected, and the detail inspector collapses so no fixed empty right
        // column remains on the diagnostics page.
        Assert.Contains("x:Name=\"MaintenanceDiagnosticsTable\"", maintenanceText);
        Assert.Contains("<DataTrigger Binding=\"{Binding SelectedFinding}\" Value=\"{x:Null}\">", maintenanceText);
        Assert.Contains("<Setter Property=\"Grid.ColumnSpan\" Value=\"3\"/>", maintenanceText);
        Assert.Contains("<Setter Property=\"Visibility\" Value=\"Collapsed\"/>", maintenanceText);
        Assert.Contains("<Setter Property=\"Visibility\" Value=\"Visible\"/>", maintenanceText);

        // The full diagnostic summary left the detail inspector and owns a full-width
        // overview page instead of being squeezed into the 360-DIP column.
        var summary = maintenance.Descendants().Single(element =>
            element.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value == "MaintenanceDiagnosticSummaryGrid");
        Assert.Null(summary.Attribute("Grid.Row"));
        Assert.Null(summary.Attribute("Grid.ColumnSpan"));
        Assert.Contains(summary.Ancestors(), ancestor =>
            ancestor.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value == "MaintenanceDiagnosticsOverviewScrollSurface");
        Assert.Contains("MaintenanceDiagnosticsInspector.MaxHeight = showDiagnosticsInspector && stackDiagnostics ? Math.Max(150, height * 0.34) : double.PositiveInfinity", File.ReadAllText(maintenancePath + ".cs"));
    }

    [Fact]
    public void MaintenanceReleasesEmptyInspectorColumns()
    {
        Exception? exception = null;
        var emptyDiagnosticsGutter = -1d;
        var emptyDiagnosticsInspector = -1d;
        var emptyDiagnosticsStackRow = GridUnitType.Auto;
        var emptyAuditGutter = -1d;
        var emptyAuditInspector = -1d;
        var emptyAuditStackRow = GridUnitType.Auto;
        var emptyProcessGutter = -1d;
        var emptyProcessInspector = -1d;
        var emptyProcessStackRow = GridUnitType.Auto;
        var selectedDiagnosticsGutter = -1d;
        var selectedDiagnosticsInspector = -1d;
        var selectedAuditGutter = -1d;
        var selectedAuditInspector = -1d;
        var selectedProcessGutter = -1d;
        var selectedProcessInspector = -1d;

        var thread = new Thread(() =>
        {
            try
            {
                var view = new MaintenanceView();
                var viewType = typeof(MaintenanceView);
                var diagnosticsLayout = (Grid)viewType
                    .GetField("MaintenanceDiagnosticsLayout", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .GetValue(view)!;
                var auditLayout = (Grid)viewType
                    .GetField("MaintenanceAuditLayout", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .GetValue(view)!;
                var processLayout = (Grid)viewType
                    .GetField("MaintenanceProcessLayout", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .GetValue(view)!;
                var diagnosticsInspector = (ScrollViewer)viewType
                    .GetField("MaintenanceDiagnosticsInspector", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .GetValue(view)!;
                var auditInspector = (ScrollViewer)viewType
                    .GetField("MaintenanceAuditInspector", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .GetValue(view)!;
                var processInspector = (Border)viewType
                    .GetField("MaintenanceProcessInspector", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .GetValue(view)!;

                diagnosticsInspector.Visibility = Visibility.Collapsed;
                auditInspector.Visibility = Visibility.Collapsed;
                processInspector.Visibility = Visibility.Collapsed;
                view.ApplyResponsiveLayout(1280, 720);
                emptyDiagnosticsGutter = diagnosticsLayout.ColumnDefinitions[1].Width.Value;
                emptyDiagnosticsInspector = diagnosticsLayout.ColumnDefinitions[2].Width.Value;
                emptyDiagnosticsStackRow = diagnosticsLayout.RowDefinitions[2].Height.GridUnitType;
                emptyAuditGutter = auditLayout.ColumnDefinitions[1].Width.Value;
                emptyAuditInspector = auditLayout.ColumnDefinitions[2].Width.Value;
                emptyAuditStackRow = auditLayout.RowDefinitions[1].Height.GridUnitType;
                emptyProcessGutter = processLayout.ColumnDefinitions[1].Width.Value;
                emptyProcessInspector = processLayout.ColumnDefinitions[2].Width.Value;
                emptyProcessStackRow = processLayout.RowDefinitions[2].Height.GridUnitType;

                diagnosticsInspector.Visibility = Visibility.Visible;
                auditInspector.Visibility = Visibility.Visible;
                processInspector.Visibility = Visibility.Visible;
                view.ApplyResponsiveLayout(1280, 720);
                selectedDiagnosticsGutter = diagnosticsLayout.ColumnDefinitions[1].Width.Value;
                selectedDiagnosticsInspector = diagnosticsLayout.ColumnDefinitions[2].Width.Value;
                selectedAuditGutter = auditLayout.ColumnDefinitions[1].Width.Value;
                selectedAuditInspector = auditLayout.ColumnDefinitions[2].Width.Value;
                selectedProcessGutter = processLayout.ColumnDefinitions[1].Width.Value;
                selectedProcessInspector = processLayout.ColumnDefinitions[2].Width.Value;
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
        Assert.Equal(0, emptyDiagnosticsGutter);
        Assert.Equal(0, emptyDiagnosticsInspector);
        Assert.Equal(GridUnitType.Pixel, emptyDiagnosticsStackRow);
        Assert.Equal(0, emptyAuditGutter);
        Assert.Equal(0, emptyAuditInspector);
        Assert.Equal(GridUnitType.Pixel, emptyAuditStackRow);
        Assert.Equal(0, emptyProcessGutter);
        Assert.Equal(0, emptyProcessInspector);
        Assert.Equal(GridUnitType.Pixel, emptyProcessStackRow);
        Assert.Equal(14, selectedDiagnosticsGutter);
        Assert.True(selectedDiagnosticsInspector > 0);
        Assert.Equal(14, selectedAuditGutter);
        Assert.True(selectedAuditInspector > 0);
        Assert.Equal(14, selectedProcessGutter);
        Assert.True(selectedProcessInspector > 0);
    }

    [Fact]
    public void MaintenanceProcessTableSpansFullWidthUntilAMappingIsSelected()
    {
        var repositoryRoot = FindRepositoryRoot();
        var maintenancePath = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MaintenanceView.xaml");
        var maintenanceText = File.ReadAllText(maintenancePath);
        var maintenance = XDocument.Parse(maintenanceText);
        var maintenanceCode = File.ReadAllText(maintenancePath + ".cs");
        var xamlName = XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml");

        Assert.Contains(maintenance.Descendants(), element => (string?)element.Attribute(xamlName) == "MaintenanceProcessTable");
        var processGrid = Assert.Single(maintenance.Descendants(), element =>
            element.Name.LocalName == "DataGrid" && (string?)element.Attribute(xamlName) == "MaintenanceProcessGrid");
        Assert.Equal("{StaticResource MaintenanceDataGrid}", (string?)processGrid.Attribute("Style"));
        Assert.Contains(maintenance.Descendants(), element => (string?)element.Attribute(xamlName) == "MaintenanceProcessInspector");
        Assert.Contains("MaintenanceProcessGrid.MinHeight = 0", maintenanceCode);
        Assert.Contains("<DataTrigger Binding=\"{Binding SelectedProcessMapping}\" Value=\"{x:Null}\">", maintenanceText);
        Assert.Contains("Command=\"{Binding DeleteProcessMappingCommand}\" CommandParameter=\"{Binding SelectedProcessMapping}\"", maintenanceText);
        Assert.Contains("CommandParameter=\"{Binding}\" AutomationProperties.Name=\"{Binding ExecutableName}\"", maintenanceText);
        Assert.Contains("Command=\"{Binding SaveProcessMappingCommand}\"", maintenanceText);
        Assert.Contains("SelectedItem=\"{Binding ProcessMappingTargetGame}\"", maintenanceText);
    }

    [Fact]
    public void MaintenanceCompactInspectorsDefaultClosedAndToggleOpen()
    {
        Exception? exception = null;
        var diagnosticsClosed = false;
        var processClosed = false;
        var diagnosticsOpened = false;
        var processOpened = false;

        var thread = new Thread(() =>
        {
            try
            {
                var view = new MaintenanceView();
                var viewType = typeof(MaintenanceView);
                var findings = (DataGrid)viewType.GetField("FindingsGrid", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var process = (DataGrid)viewType.GetField("MaintenanceProcessGrid", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var diagnosticsInspector = (ScrollViewer)viewType.GetField("MaintenanceDiagnosticsInspector", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var processInspector = (Border)viewType.GetField("MaintenanceProcessInspector", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var diagnosticsButton = (GameSaveCenter.Playnite.Controls.Button)viewType.GetField("MaintenanceDiagnosticsCompactDetailsButton", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var processButton = (GameSaveCenter.Playnite.Controls.Button)viewType.GetField("MaintenanceProcessCompactDetailsButton", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var selected = new object();
                findings.ItemsSource = new[] { selected };
                findings.SelectedItem = selected;
                process.ItemsSource = new[] { selected };
                process.SelectedItem = selected;

                view.ApplyResponsiveLayout(900, 640);
                diagnosticsClosed = diagnosticsInspector.Visibility == Visibility.Collapsed
                    && diagnosticsButton.Visibility == Visibility.Visible;
                processClosed = processInspector.Visibility == Visibility.Collapsed
                    && processButton.Visibility == Visibility.Visible;

                viewType.GetMethod("OnMaintenanceDiagnosticsCompactDetailsClick", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(view, new object[] { diagnosticsButton, new RoutedEventArgs() });
                viewType.GetMethod("OnMaintenanceProcessCompactDetailsClick", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(view, new object[] { processButton, new RoutedEventArgs() });
                diagnosticsOpened = diagnosticsInspector.Visibility == Visibility.Visible
                    && ((string)diagnosticsButton.Content).Contains("收起")
                    && ReferenceEquals(findings.SelectedItem, selected);
                processOpened = processInspector.Visibility == Visibility.Visible
                    && ((string)processButton.Content).Contains("收起")
                    && ReferenceEquals(process.SelectedItem, selected);
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
        Assert.True(diagnosticsClosed);
        Assert.True(processClosed);
        Assert.True(diagnosticsOpened);
        Assert.True(processOpened);
    }

    [LegacyProductionUiBaselineFact]
    public void MaintenanceDeviceStateUsesAStarTableRowAndInternalScrolling()
    {
        var repositoryRoot = FindRepositoryRoot();
        var maintenancePath = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MaintenanceView.xaml");
        var maintenanceText = File.ReadAllText(maintenancePath);
        var maintenance = XDocument.Parse(maintenanceText);
        var devicePageScroller = maintenance.Descendants().Single(element =>
            element.Name.LocalName == "Grid" &&
            element.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value == "MaintenanceDeviceScrollSurface");
        Assert.Null(devicePageScroller.Attribute("VerticalScrollBarVisibility"));
        Assert.Null(devicePageScroller.Attribute("HorizontalScrollBarVisibility"));
        Assert.Contains("x:Name=\"MaintenanceDeviceInspectorScrollViewer\"", maintenanceText);
        Assert.Contains("<RowDefinition Height=\"Auto\"/><RowDefinition Height=\"Auto\"/><RowDefinition Height=\"*\"/>", maintenanceText);
        Assert.Contains("x:Name=\"MaintenanceDeviceGrid\" Style=\"{StaticResource MaintenanceDataGrid}\"", maintenanceText);
        Assert.DoesNotContain("x:Name=\"MaintenanceDeviceGrid\" Height=\"{DynamicResource GscTableViewportHeight}\"", maintenanceText);
        Assert.Contains("MaintenanceDeviceGrid.Height = double.NaN", File.ReadAllText(maintenancePath + ".cs"));
        Assert.Contains("MaintenanceDeviceGrid.MaxHeight = double.PositiveInfinity", File.ReadAllText(maintenancePath + ".cs"));
        Assert.Contains("ItemsSource=\"{Binding DeviceComparisons}\"", maintenanceText);
    }

    [Fact]
    public void TrainerInspectorFillsTheWorkspaceAndOnlyCapsWhenStacked()
    {
        var repositoryRoot = FindRepositoryRoot();
        var trainerPath = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "TrainerCenterView.xaml");
        var trainerCodePath = trainerPath + ".cs";
        var trainerText = File.ReadAllText(trainerPath);
        var trainer = XDocument.Parse(trainerText);
        var trainerCode = File.ReadAllText(trainerCodePath);
        var scrollViewer = trainer.Descendants().Single(element =>
            element.Name.LocalName == "ScrollViewer" && element.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value == "TrainerToolsSettingsScrollViewer");

        Assert.Equal("Auto", scrollViewer.Attribute("VerticalScrollBarVisibility")?.Value);
        Assert.Equal("Disabled", scrollViewer.Attribute("HorizontalScrollBarVisibility")?.Value);
        Assert.Null(scrollViewer.Attribute("MaxHeight"));
        Assert.Contains("TrainerToolsSettingsScrollViewer.MaxHeight = double.PositiveInfinity", trainerCode);
        Assert.Contains("TrainerToolsSettingsScrollViewer.MaxHeight = showInspector && stackInstalled", trainerCode);
        Assert.Contains("var installedInspectorHeight = Math.Max(160, Math.Min(420, installedHeight - tableMinHeight - 72))", trainerCode);
        Assert.Contains("VerticalContentAlignment=\"Stretch\"", trainerText);
        Assert.Contains("Style=\"{DynamicResource GscRedesignSectionCard}\"", trainerText);
        Assert.Contains("ScrollViewer.VerticalScrollBarVisibility\" Value=\"Auto\"", trainerText);
        Assert.Contains("ScrollViewer.HorizontalScrollBarVisibility\" Value=\"Disabled\"", trainerText);
        Assert.Contains("BasedOn=\"{StaticResource GscInspectorScrollViewer}\"", trainerText);
        Assert.Contains("<DataTrigger Binding=\"{Binding SelectedGameTool}\" Value=\"{x:Null}\">", trainerText);
    }

    [LegacyProductionUiBaselineFact]
    public void TrainerInspectorReleasesEmptyRightColumn()
    {
        Exception? exception = null;
        var emptyGutterWidth = -1d;
        var emptyInspectorWidth = -1d;
        var emptyStackedRowType = GridUnitType.Auto;
        var selectedGutterWidth = -1d;
        var selectedInspectorWidth = -1d;
        var selectedInspectorUnitType = GridUnitType.Auto;
        var emptyCompactRowType = GridUnitType.Auto;
        var selectedCompactRowType = GridUnitType.Pixel;

        var thread = new Thread(() =>
        {
            try
            {
                var view = new TrainerCenterView();
                var layout = (Grid)typeof(TrainerCenterView)
                    .GetField("InstalledToolsLayout", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .GetValue(view)!;
                var inspector = (ScrollViewer)typeof(TrainerCenterView)
                    .GetField("TrainerToolsSettingsScrollViewer", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .GetValue(view)!;
                var list = (ListBox)typeof(TrainerCenterView)
                    .GetField("TrainerToolsList", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .GetValue(view)!;
                var button = (GameSaveCenter.Playnite.Controls.Button)typeof(TrainerCenterView)
                    .GetField("TrainerToolsCompactDetailsButton", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .GetValue(view)!;

                inspector.Visibility = Visibility.Collapsed;
                view.ApplyResponsiveLayout(1280, 720);
                emptyGutterWidth = layout.ColumnDefinitions[1].Width.Value;
                emptyInspectorWidth = layout.ColumnDefinitions[2].Width.Value;
                emptyStackedRowType = layout.RowDefinitions[3].Height.GridUnitType;

                var selected = new object();
                list.ItemsSource = new[] { selected };
                list.SelectedItem = selected;
                inspector.Visibility = Visibility.Visible;
                view.ApplyResponsiveLayout(1280, 720);
                selectedGutterWidth = layout.ColumnDefinitions[1].Width.Value;
                selectedInspectorWidth = layout.ColumnDefinitions[2].Width.Value;
                selectedInspectorUnitType = layout.ColumnDefinitions[2].Width.GridUnitType;

                inspector.Visibility = Visibility.Collapsed;
                view.ApplyResponsiveLayout(1024, 640);
                emptyCompactRowType = layout.RowDefinitions[3].Height.GridUnitType;

                typeof(TrainerCenterView)
                    .GetMethod("OnTrainerToolsCompactDetailsClick", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(view, new object[] { button, new RoutedEventArgs() });
                selectedCompactRowType = layout.RowDefinitions[3].Height.GridUnitType;
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
        Assert.Equal(0, emptyGutterWidth);
        Assert.Equal(0, emptyInspectorWidth);
        Assert.Equal(GridUnitType.Pixel, emptyStackedRowType);
        Assert.Equal(14, selectedGutterWidth);
        Assert.True(selectedInspectorWidth > 0);
        Assert.Equal(GridUnitType.Pixel, selectedInspectorUnitType);
        Assert.Equal(GridUnitType.Pixel, emptyCompactRowType);
        Assert.Equal(GridUnitType.Auto, selectedCompactRowType);
    }

    [Fact]
    public void SaveCenterKeepsTableRowsVisibleWhenMetadataActionsWrap()
    {
        var repositoryRoot = FindRepositoryRoot();
        var savePath = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "SaveCenterView.xaml");
        var saveCodePath = savePath + ".cs";
        var saveText = File.ReadAllText(savePath);
        var saveCode = File.ReadAllText(saveCodePath);
        var save = XDocument.Parse(saveText);

        foreach (var name in new[] { "SaveHistoryActionsScrollViewer", "SaveCandidateInspectorScrollViewer" })
        {
            var viewer = save.Descendants().Single(element =>
                element.Name.LocalName == "ScrollViewer" &&
                element.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value == name);
            Assert.Equal("Auto", viewer.Attribute("VerticalScrollBarVisibility")?.Value);
            Assert.Equal("Disabled", viewer.Attribute("HorizontalScrollBarVisibility")?.Value);
            Assert.Null(viewer.Attribute("Style"));
            var inspectorStyle = viewer.Descendants().Single(element =>
                element.Name.LocalName == "Style" &&
                element.Attribute("BasedOn")?.Value == "{StaticResource GscWorkspaceInspectorScrollViewer}");
            Assert.Equal("{StaticResource GscWorkspaceInspectorScrollViewer}", inspectorStyle.Attribute("BasedOn")?.Value);
            Assert.Equal("Border", viewer.Parent!.Name.LocalName);
            Assert.Equal("True", viewer.Parent.Attribute("ClipToBounds")?.Value);
        }

        Assert.Contains("SaveHistoryActionsScrollViewer.MaxHeight = showHistoryInspector", saveCode);
        Assert.Contains("compact ? historyInspectorHeight : Math.Max(0, tableViewportHeight + historyFrameChromeHeight - 30)", saveCode);
        Assert.Contains("SaveCandidateInspectorScrollViewer.MaxHeight = showCandidateInspector", saveCode);
        Assert.Contains("compact ? candidateInspectorHeight : Math.Max(0, candidateTableViewportHeight + candidateFrameChromeHeight - 30)", saveCode);
        Assert.Contains("Grid.SetRow(SaveCandidateInspectorFrame, compact ? 1 : 0)", saveCode);
        Assert.Contains("SaveCandidateInspectorScrollViewer", saveText);
        Assert.Contains("<DataTrigger Binding=\"{Binding SelectedBackup}\" Value=\"{x:Null}\">", saveText);
        Assert.Contains("<DataTrigger Binding=\"{Binding SelectedCandidate}\" Value=\"{x:Null}\">", saveText);
        Assert.DoesNotContain("SaveCandidateReasonScrollViewer", saveText);
        Assert.DoesNotContain("SaveCandidateActionsScrollViewer", saveText);
        Assert.DoesNotContain("<Border Grid.Row=\"1\" Style=\"{DynamicResource GscSurface}\"", saveText);
    }

    [Fact]
    public void SaveCenterCompactModeKeepsRestoreAvailabilityAccessibleWithoutTakingTableRows()
    {
        Exception? exception = null;
        var compactHintMoved = false;
        var wideHintRestored = false;

        var thread = new Thread(() =>
        {
            try
            {
                var view = new SaveCenterView();
                var viewType = typeof(SaveCenterView);
                var historyGrid = (DataGrid)viewType.GetField("SaveHistoryGrid", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var pageHint = (Border)viewType.GetField("SaveHistoryRestoreAvailabilityHint", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var inspectorHint = (Border)viewType.GetField("SaveHistoryInspectorAvailabilityHint", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var detailsButton = (GameSaveCenter.Playnite.Controls.Button)viewType.GetField("SaveHistoryCompactDetailsButton", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;

                var selected = new object();
                historyGrid.ItemsSource = new[] { selected };
                historyGrid.SelectedItem = selected;

                view.ApplyResponsiveLayout(744, 460);
                compactHintMoved = pageHint.Visibility == Visibility.Collapsed
                    && inspectorHint.Visibility == Visibility.Visible
                    && detailsButton.Visibility == Visibility.Visible;

                view.ApplyResponsiveLayout(1116, 660);
                wideHintRestored = pageHint.Visibility == Visibility.Visible
                    && inspectorHint.Visibility == Visibility.Collapsed
                    && detailsButton.Visibility == Visibility.Collapsed;
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
        Assert.True(compactHintMoved, "Compact mode should move the full safety hint into the reachable inspector and leave the table footer free.");
        Assert.True(wideHintRestored, "Wide mode should restore the inline safety hint and hide the compact details entry.");
    }

    [LegacyProductionUiBaselineFact]
    public void SaveCenterCompactInspectorsDefaultToDetailsButtonAndToggleOpen()
    {
        Exception? exception = null;
        var historyInspectorCollapsed = false;
        var candidateInspectorCollapsed = false;
        var historyButtonVisible = false;
        var candidateButtonVisible = false;
        var historyOpened = false;
        var candidateOpened = false;

        var thread = new Thread(() =>
        {
            try
            {
                var view = new SaveCenterView();
                var viewType = typeof(SaveCenterView);
                var historyGrid = (DataGrid)viewType.GetField("SaveHistoryGrid", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var candidateGrid = (DataGrid)viewType.GetField("SaveCandidateGrid", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var historyInspector = (ScrollViewer)viewType.GetField("SaveHistoryActionsScrollViewer", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var candidateInspector = (ScrollViewer)viewType.GetField("SaveCandidateInspectorScrollViewer", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var historyButton = (GameSaveCenter.Playnite.Controls.Button)viewType.GetField("SaveHistoryCompactDetailsButton", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var candidateButton = (GameSaveCenter.Playnite.Controls.Button)viewType.GetField("SaveCandidateCompactDetailsButton", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;

                var selected = new object();
                historyGrid.ItemsSource = new[] { selected };
                historyGrid.SelectedItem = selected;
                candidateGrid.ItemsSource = new[] { selected };
                candidateGrid.SelectedItem = selected;

                view.ApplyResponsiveLayout(1024, 640);
                historyInspectorCollapsed = historyInspector.Visibility == Visibility.Collapsed;
                candidateInspectorCollapsed = candidateInspector.Visibility == Visibility.Collapsed;
                historyButtonVisible = historyButton.Visibility == Visibility.Visible;
                candidateButtonVisible = candidateButton.Visibility == Visibility.Visible;

                viewType.GetMethod("OnSaveHistoryCompactDetailsClick", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(view, new object[] { historyButton, new RoutedEventArgs() });
                viewType.GetMethod("OnSaveCandidateCompactDetailsClick", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(view, new object[] { candidateButton, new RoutedEventArgs() });
                historyOpened = historyInspector.Visibility == Visibility.Visible && ((string)historyButton.Content).Contains("收起");
                candidateOpened = candidateInspector.Visibility == Visibility.Visible && ((string)candidateButton.Content).Contains("收起");
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
        Assert.True(historyInspectorCollapsed);
        Assert.True(candidateInspectorCollapsed);
        Assert.True(historyButtonVisible);
        Assert.True(candidateButtonVisible);
        Assert.True(historyOpened);
        Assert.True(candidateOpened);
    }

    [LegacyProductionUiBaselineFact]
    public void SaveCenterInspectorsRestoreAfterCompactResize()
    {
        Exception? exception = null;
        var wideVisible = false;
        var compactCollapsed = false;
        var restoredVisible = false;
        var restoredButtonsHidden = false;

        var thread = new Thread(() =>
        {
            try
            {
                var view = new SaveCenterView();
                var viewType = typeof(SaveCenterView);
                var historyGrid = (DataGrid)viewType.GetField("SaveHistoryGrid", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var candidateGrid = (DataGrid)viewType.GetField("SaveCandidateGrid", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var historyInspector = (ScrollViewer)viewType.GetField("SaveHistoryActionsScrollViewer", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var candidateInspector = (ScrollViewer)viewType.GetField("SaveCandidateInspectorScrollViewer", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var historyButton = (GameSaveCenter.Playnite.Controls.Button)viewType.GetField("SaveHistoryCompactDetailsButton", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var candidateButton = (GameSaveCenter.Playnite.Controls.Button)viewType.GetField("SaveCandidateCompactDetailsButton", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var selected = new object();
                historyGrid.ItemsSource = new[] { selected };
                historyGrid.SelectedItem = selected;
                candidateGrid.ItemsSource = new[] { selected };
                candidateGrid.SelectedItem = selected;

                view.ApplyResponsiveLayout(1280, 800);
                wideVisible = historyInspector.Visibility == Visibility.Visible
                    && candidateInspector.Visibility == Visibility.Visible;

                view.ApplyResponsiveLayout(1024, 640);
                compactCollapsed = historyInspector.Visibility == Visibility.Collapsed
                    && candidateInspector.Visibility == Visibility.Collapsed;

                view.ApplyResponsiveLayout(1280, 800);
                restoredVisible = historyInspector.Visibility == Visibility.Visible
                    && candidateInspector.Visibility == Visibility.Visible;
                restoredButtonsHidden = historyButton.Visibility == Visibility.Collapsed
                    && candidateButton.Visibility == Visibility.Collapsed;
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
        Assert.True(wideVisible);
        Assert.True(compactCollapsed);
        Assert.True(restoredVisible);
        Assert.True(restoredButtonsHidden);
    }

    [LegacyProductionUiBaselineFact]
    public void SaveCenterReleasesEmptyHistoryAndCandidateInspectors()
    {
        Exception? exception = null;
        var emptyHistoryGutter = -1d;
        var emptyHistoryInspector = -1d;
        var emptyHistoryStackRow = GridUnitType.Auto;
        var emptyCandidateGutter = -1d;
        var emptyCandidateInspector = -1d;
        var emptyCandidateStackRow = GridUnitType.Auto;
        var selectedHistoryGutter = -1d;
        var selectedHistoryInspector = -1d;
        var selectedCandidateGutter = -1d;
        var selectedCandidateInspector = -1d;
        var compactHistoryStackRow = GridUnitType.Pixel;
        var compactCandidateStackRow = GridUnitType.Pixel;

        var thread = new Thread(() =>
        {
            try
            {
                var view = new SaveCenterView();
                var viewType = typeof(SaveCenterView);
                var historyLayout = (Grid)viewType
                    .GetField("SaveHistoryLayout", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .GetValue(view)!;
                var candidateLayout = (Grid)viewType
                    .GetField("SaveCandidateLayout", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .GetValue(view)!;
                var historyInspector = (ScrollViewer)viewType
                    .GetField("SaveHistoryActionsScrollViewer", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .GetValue(view)!;
                var candidateInspector = (ScrollViewer)viewType
                    .GetField("SaveCandidateInspectorScrollViewer", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .GetValue(view)!;
                var historyGrid = (DataGrid)viewType
                    .GetField("SaveHistoryGrid", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .GetValue(view)!;
                var candidateGrid = (DataGrid)viewType
                    .GetField("SaveCandidateGrid", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .GetValue(view)!;
                var historyButton = (GameSaveCenter.Playnite.Controls.Button)viewType
                    .GetField("SaveHistoryCompactDetailsButton", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .GetValue(view)!;
                var candidateButton = (GameSaveCenter.Playnite.Controls.Button)viewType
                    .GetField("SaveCandidateCompactDetailsButton", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .GetValue(view)!;

                historyInspector.Visibility = Visibility.Collapsed;
                candidateInspector.Visibility = Visibility.Collapsed;
                view.ApplyResponsiveLayout(1280, 800);
                emptyHistoryGutter = historyLayout.ColumnDefinitions[1].Width.Value;
                emptyHistoryInspector = historyLayout.ColumnDefinitions[2].Width.Value;
                emptyHistoryStackRow = historyLayout.RowDefinitions[1].Height.GridUnitType;
                emptyCandidateGutter = candidateLayout.ColumnDefinitions[1].Width.Value;
                emptyCandidateInspector = candidateLayout.ColumnDefinitions[2].Width.Value;
                emptyCandidateStackRow = candidateLayout.RowDefinitions[1].Height.GridUnitType;

                var selected = new object();
                historyGrid.ItemsSource = new[] { selected };
                historyGrid.SelectedItem = selected;
                candidateGrid.ItemsSource = new[] { selected };
                candidateGrid.SelectedItem = selected;
                historyInspector.Visibility = Visibility.Visible;
                candidateInspector.Visibility = Visibility.Visible;
                view.ApplyResponsiveLayout(1280, 800);
                selectedHistoryGutter = historyLayout.ColumnDefinitions[1].Width.Value;
                selectedHistoryInspector = historyLayout.ColumnDefinitions[2].Width.Value;
                selectedCandidateGutter = candidateLayout.ColumnDefinitions[1].Width.Value;
                selectedCandidateInspector = candidateLayout.ColumnDefinitions[2].Width.Value;

                viewType.GetMethod("OnSaveHistoryCompactDetailsClick", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(view, new object[] { historyButton, new RoutedEventArgs() });
                viewType.GetMethod("OnSaveCandidateCompactDetailsClick", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(view, new object[] { candidateButton, new RoutedEventArgs() });
                view.ApplyResponsiveLayout(1024, 640);
                compactHistoryStackRow = historyLayout.RowDefinitions[1].Height.GridUnitType;
                compactCandidateStackRow = candidateLayout.RowDefinitions[1].Height.GridUnitType;
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
        Assert.Equal(0, emptyHistoryGutter);
        Assert.Equal(0, emptyHistoryInspector);
        Assert.Equal(GridUnitType.Pixel, emptyHistoryStackRow);
        Assert.Equal(0, emptyCandidateGutter);
        Assert.Equal(0, emptyCandidateInspector);
        Assert.Equal(GridUnitType.Pixel, emptyCandidateStackRow);
        Assert.Equal(14, selectedHistoryGutter);
        Assert.True(selectedHistoryInspector > 0);
        Assert.Equal(14, selectedCandidateGutter);
        Assert.True(selectedCandidateInspector > 0);
        Assert.Equal(GridUnitType.Auto, compactHistoryStackRow);
        Assert.Equal(GridUnitType.Auto, compactCandidateStackRow);
    }

    [LegacyProductionUiBaselineFact]
    public void SaveCenterProvidesDemoComparisonAndRetentionInspector()
    {
        var repositoryRoot = FindRepositoryRoot();
        var savePath = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "SaveCenterView.xaml");
        var saveText = File.ReadAllText(savePath);
        var saveCode = File.ReadAllText(savePath + ".cs");

        Assert.Contains("<TabItem Header=\"比较与保留\">", saveText);
        Assert.Contains("x:Name=\"SaveCompareLayout\"", saveText);
        Assert.Contains("x:Name=\"SaveCompareRetentionScrollViewer\"", saveText);
        Assert.Contains("x:Name=\"SaveCompareMainScrollViewer\"", saveText);
        Assert.Contains("{Binding DiffAddedMatchCount", saveText);
        Assert.Contains("{Binding DiffModifiedMatchCount", saveText);
        Assert.Contains("{Binding DiffRemovedMatchCount", saveText);
        Assert.Contains("ItemsSource=\"{Binding DiffAddedPaths}\"", saveText);
        Assert.Contains("ItemsSource=\"{Binding DiffModifiedPaths}\"", saveText);
        Assert.Contains("ItemsSource=\"{Binding DiffRemovedPaths}\"", saveText);
        Assert.Contains("{Binding LastBackupDiff.UnchangedCount", saveText);
        Assert.Contains("{Binding LastBackupDiff.TotalBytesDeltaDisplay", saveText);
        Assert.Contains("{Binding DiffComparedSummary", saveText);
        Assert.Contains("{Binding LastRetentionPreview.KeepBackupIds.Count", saveText);
        Assert.Contains("Command=\"{Binding CompareBackupCommand}\"", saveText);
        Assert.Contains("Command=\"{Binding PreviewRetentionCommand}\"", saveText);
        Assert.Contains("TargetNullValue=等待比较, FallbackValue=等待比较", saveText);
        Assert.Contains("Text=\"版本比较\" Style=\"{DynamicResource GscSectionTitleStyle}\" VerticalAlignment=\"Center\"", saveText);
        Assert.Contains("SelectedBackup.SourceDisplay", saveText);
        Assert.Contains("SelectedBackup.OperatingSystemDisplay", saveText);
        Assert.Contains("SelectedBackup.RestoreReadinessCheckedDisplay", saveText);
        Assert.Contains("选择两个版本后，比较结果会显示在这里。", saveText);
        Assert.Contains("x:Name=\"SaveComparePageScrollViewer\"", saveText);
        Assert.Contains("MinWidth=\"880\"", saveText);
        Assert.Contains("HorizontalScrollBarVisibility=\"Auto\"", saveText);
        Assert.Contains("建议保留", saveText);
        Assert.Contains("候选清理（需二次确认）", saveText);
        Assert.Contains("SaveComparePageScrollViewer.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;", saveCode);
        Assert.Contains("SaveCompareRetentionScrollViewer.MaxHeight = double.PositiveInfinity;", saveCode);
        Assert.Contains("SaveCompareMainScrollViewer.MaxHeight = double.PositiveInfinity;", saveCode);
        Assert.DoesNotContain("var stackCompare =", saveCode);
        Assert.DoesNotContain("MaxHeight=\"260\"", saveText);

        var viewModelPath = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "ViewModels", "DashboardViewModel.cs");
        var viewModelText = File.ReadAllText(viewModelPath);
        Assert.Contains("var comparedSummary =", viewModelText);
        Assert.Contains("var backupId = backup.BackupId;", viewModelText);
        Assert.Contains("PlayniteId = gameId", viewModelText);
        Assert.Contains("BackupId = backupId", viewModelText);
        Assert.Contains("var currentIndex = Backups.IndexOf(SelectedBackup);", viewModelText);
        Assert.Contains("ClearBackupComparison();", viewModelText);
    }

    [Fact]
    public void SaveCenterPathWorkspaceShowsRealRuleAndValidationEntryPoints()
    {
        var repositoryRoot = FindRepositoryRoot();
        var savePath = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "SaveCenterView.xaml");
        var save = XDocument.Parse(File.ReadAllText(savePath));
        var pathWorkspace = save.Descendants().Single(element =>
            element.Name.LocalName == "TabItem" && element.Attribute("Header")?.Value == "路径与校验");
        var pathText = pathWorkspace.ToString();

        Assert.Contains("x:Name=\"SaveCandidateLayout\"", pathText);
        Assert.Contains("Text=\"当前存档规则\"", pathText);
        Assert.Contains("{Binding SelectedGame.LudusaviName", pathText);
        Assert.Contains("{Binding SelectedGame.HealthStateDisplay", pathText);
        Assert.Contains("Command=\"{Binding DetectPathsCommand}\"", pathText);
        Assert.Contains("Command=\"{Binding ValidateCommand}\"", pathText);
        Assert.Contains("Command=\"{Binding LoadDetailsCommand}\"", pathText);
        Assert.Contains("ItemsSource=\"{Binding SaveCandidates}\"", pathText);
        Assert.Contains("x:Name=\"SaveCandidateInspectorScrollViewer\"", pathText);
        Assert.Contains("Command=\"{Binding AcceptCandidateCommand}\"", pathText);
        foreach (var name in new[] { "AddManagedRule", "RefreshManagedRules", "EnableManagedRule", "DisableManagedRule", "RemoveManagedRule" })
            Assert.Contains("Command=\"{Binding " + name + "Command}\"", pathText);
        Assert.Contains("ItemsSource=\"{Binding ManagedRules}\"", pathText);
        Assert.Contains("IsChecked=\"{Binding IncludeCandidateChildren}\"", pathText);
        Assert.Contains("IsChecked=\"{Binding IncludeRuleChildren}\"", pathText);
        Assert.Contains("Command=\"{Binding RejectCandidateCommand}\"", pathText);
    }

    [Fact]
    public void MaintenanceDeviceActionsUseSingleFiniteScrollChannel()
    {
        var repositoryRoot = FindRepositoryRoot();
        var maintenancePath = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MaintenanceView.xaml");
        var maintenanceText = File.ReadAllText(maintenancePath);
        var maintenanceCode = File.ReadAllText(maintenancePath + ".cs");
        var maintenance = XDocument.Parse(maintenanceText);

        // The device inspector is the single right-column scroll owner: one scroll
        // channel owns both the manual decision and the protected remote restore,
        // so the page never has two competing scroll bars beside the table.
        Assert.DoesNotContain("MaintenanceDeviceDecisionScrollViewer", maintenanceText);
        Assert.DoesNotContain("MaintenanceRemoteRestoreScrollViewer", maintenanceText);
        var viewer = maintenance.Descendants().Single(element =>
            element.Name.LocalName == "ScrollViewer" &&
            element.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value == "MaintenanceDeviceInspectorScrollViewer");
        Assert.Equal("Auto", viewer.Attribute("VerticalScrollBarVisibility")?.Value);
        Assert.Equal("Disabled", viewer.Attribute("HorizontalScrollBarVisibility")?.Value);
        Assert.Equal("{DynamicResource GscInspectorScrollViewer}", viewer.Attribute("Style")?.Value);
        Assert.Equal("Stretch", viewer.Attribute("VerticalContentAlignment")?.Value);
        Assert.Null(viewer.Attribute("MaxHeight"));

        Assert.Contains("MaintenanceDeviceGrid.MinHeight = tableMinHeight", maintenanceCode);
        Assert.Contains("var deviceAvailableHeight", maintenanceCode);
        Assert.Contains("MaintenanceDeviceLayout.RowDefinitions[0].ActualHeight", maintenanceCode);
        Assert.Contains("var deviceInspectorHeight", maintenanceCode);
        Assert.Contains("MaintenanceDeviceInspectorScrollViewer.MaxHeight = showDeviceInspector && stackDevice", maintenanceCode);
        Assert.Contains("x:Name=\"MaintenanceDeviceCompactDetailsButton\"", maintenanceText);
        Assert.Contains("OnMaintenanceDeviceCompactDetailsClick", maintenanceText);
        Assert.Contains("Command=\"{Binding SaveDeviceDecisionCommand}\"", maintenanceText);
        Assert.Contains("Command=\"{Binding StageRemoteBackupCommand}\"", maintenanceText);
        Assert.Contains("Command=\"{Binding RestoreStagedRemoteBackupCommand}\"", maintenanceText);
    }

    [Fact]
    public void MaintenanceProvidesReadOnlyRetentionPreviewTab()
    {
        var repositoryRoot = FindRepositoryRoot();
        var maintenancePath = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MaintenanceView.xaml");
        var maintenanceText = File.ReadAllText(maintenancePath);
        var maintenanceCode = File.ReadAllText(maintenancePath + ".cs");

        Assert.Contains("<TabItem Header=\"保留策略\">", maintenanceText);
        Assert.Contains("Command=\"{Binding PreviewRetentionCommand}\"", maintenanceText);
        Assert.Contains("{Binding LastRetentionPreview.KeepBackupIds.Count", maintenanceText);
        Assert.Contains("{Binding LastRetentionPreview.DeleteCandidateIds.Count", maintenanceText);
        Assert.Contains("ItemsSource=\"{Binding LastRetentionPreview.KeepBackupIds}\"", maintenanceText);
        Assert.Contains("ItemsSource=\"{Binding LastRetentionPreview.DeleteCandidateIds}\"", maintenanceText);
        Assert.Contains("Style=\"{DynamicResource GscPageScrollViewer}\"", maintenanceText);
        Assert.Contains("不会自动删除", maintenanceText);
        Assert.Contains("x:Name=\"MaintenanceRetentionMetrics\"", maintenanceText);
        Assert.Contains("x:Name=\"MaintenanceRetentionDetailsLayout\"", maintenanceText);
        Assert.Contains("x:Name=\"MaintenanceRetentionKeepCard\"", maintenanceText);
        Assert.Contains("x:Name=\"MaintenanceRetentionDeleteCard\"", maintenanceText);
        Assert.Contains("MaintenanceRetentionMetrics.Columns = width >= 720 ? 3 : width >= 480 ? 2 : 1", maintenanceCode);
        Assert.Contains("var stackRetentionDetails = width < 720", maintenanceCode);
        Assert.Contains("Grid.SetRow(MaintenanceRetentionDeleteCard, stackRetentionDetails ? 1 : 0)", maintenanceCode);
        Assert.Contains("MaintenanceRetentionDeleteCard.Margin = stackRetentionDetails", maintenanceCode);
    }

    [Fact]
    public void MaintenanceRetentionPreviewReflowsDetailsAtNarrowWidth()
    {
        Exception? exception = null;
        var narrowMetricsColumns = 0;
        var narrowDeleteRow = -1;
        var narrowDeleteColumnSpan = 0;
        var narrowDeleteMargin = new Thickness();
        var narrowSecondRowType = GridUnitType.Pixel;
        var wideMetricsColumns = 0;
        var wideDeleteColumn = -1;
        var wideDeleteColumnSpan = 0;
        var wideDeleteRow = -1;
        var wideSecondRowType = GridUnitType.Auto;

        var thread = new Thread(() =>
        {
            try
            {
                var view = new MaintenanceView();
                var viewType = typeof(MaintenanceView);
                var metrics = (UniformGrid)viewType
                    .GetField("MaintenanceRetentionMetrics", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .GetValue(view)!;
                var details = (Grid)viewType
                    .GetField("MaintenanceRetentionDetailsLayout", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .GetValue(view)!;
                var deleteCard = (Border)viewType
                    .GetField("MaintenanceRetentionDeleteCard", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .GetValue(view)!;

                view.ApplyResponsiveLayout(640, 640);
                narrowMetricsColumns = metrics.Columns;
                narrowDeleteRow = Grid.GetRow(deleteCard);
                narrowDeleteColumnSpan = Grid.GetColumnSpan(deleteCard);
                narrowDeleteMargin = deleteCard.Margin;
                narrowSecondRowType = details.RowDefinitions[1].Height.GridUnitType;

                view.ApplyResponsiveLayout(820, 640);
                wideMetricsColumns = metrics.Columns;
                wideDeleteColumn = Grid.GetColumn(deleteCard);
                wideDeleteColumnSpan = Grid.GetColumnSpan(deleteCard);
                wideDeleteRow = Grid.GetRow(deleteCard);
                wideSecondRowType = details.RowDefinitions[1].Height.GridUnitType;
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
        Assert.Equal(2, narrowMetricsColumns);
        Assert.Equal(1, narrowDeleteRow);
        Assert.Equal(3, narrowDeleteColumnSpan);
        Assert.Equal(14, narrowDeleteMargin.Top);
        Assert.Equal(GridUnitType.Auto, narrowSecondRowType);
        Assert.Equal(3, wideMetricsColumns);
        Assert.Equal(2, wideDeleteColumn);
        Assert.Equal(1, wideDeleteColumnSpan);
        Assert.Equal(0, wideDeleteRow);
        Assert.Equal(GridUnitType.Pixel, wideSecondRowType);
    }

    [Fact]
    public void TrainerCenterKeepsProjectImportConfirmationTab()
    {
        var repositoryRoot = FindRepositoryRoot();
        var trainerPath = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "TrainerCenterView.xaml");
        var trainerText = File.ReadAllText(trainerPath);

        Assert.Contains("x:Key=\"TrainerTabControl\"", trainerText);
        Assert.Contains("<TabItem Header=\"已绑定工具\">", trainerText);
        Assert.Contains("<TabItem Header=\"导入确认\">", trainerText);
        Assert.DoesNotContain("Style=\"{StaticResource LabSegmented}\"", trainerText);
        Assert.Contains("ItemsSource=\"{Binding ImportEntryCandidates}\"", trainerText);
        Assert.Contains("Command=\"{Binding ConfirmGameToolImportCommand}\"", trainerText);
        Assert.Contains("Command=\"{Binding CancelGameToolImportCommand}\"", trainerText);
    }

    [Fact]
    public void HeaderActionsKeepAnInternalHorizontalScrollChannelAtNarrowWidths()
    {
        var repositoryRoot = FindRepositoryRoot();
        var dashboardPath = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml");
        var dashboard = File.ReadAllText(dashboardPath);
        var document = XDocument.Parse(dashboard);
        var scroller = document.Descendants().Single(element =>
            element.Name.LocalName == "ScrollViewer" &&
            element.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value == "TopActionsScroller");

        Assert.Equal("Auto", scroller.Attribute("HorizontalScrollBarVisibility")?.Value);
        Assert.Equal("Disabled", scroller.Attribute("VerticalScrollBarVisibility")?.Value);
        Assert.Contains("SetToolbarLabelsVisible(layout.IsToolbarLabelsVisible);", File.ReadAllText(dashboardPath + ".cs"));
    }

    [Fact]
    public void ExtractedWorkspaceViewsConstructInsideSta()
    {
        Exception? exception = null;
        var thread = new Thread(() =>
        {
            try
            {
                foreach (var pair in new (string Name, Action Factory)[]
                         {
                             ("Overview", () => _ = new OverviewView()),
                             ("Save", () => _ = new SaveCenterView()),
                             ("Trainer", () => _ = new TrainerCenterView()),
                             ("Media", () => _ = new MediaCenterView()),
                             ("Task", () => _ = new TaskCenterView()),
                             ("Maintenance", () => _ = new MaintenanceView())
                         })
                {
                    try { pair.Factory(); }
                    catch (Exception caught) { exception = new InvalidOperationException(pair.Name, caught); break; }
                }
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(exception);
    }

    [LegacyProductionUiBaselineFact]
    public void ExtractedWorkspacesRetainTheLessObviousOperationalEntrypoints()
    {
        var repositoryRoot = FindRepositoryRoot();
        var media = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MediaCenterView.xaml"));
        var maintenance = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MaintenanceView.xaml"));
        var trainer = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "TrainerCenterView.xaml"));
        var trainerCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "TrainerCenterView.xaml.cs"));
        var mediaCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MediaCenterView.xaml.cs"));
        var maintenanceCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MaintenanceView.xaml.cs"));
        var taskCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "TaskCenterView.xaml.cs"));
        var dashboard = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml"));
        var productionShell = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "AcrylicProductionShellView.xaml"));
        var overview = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "OverviewView.xaml"));
        var saves = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "SaveCenterView.xaml"));
        var workspaceCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml.cs"));
        var redesign = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "Redesign.xaml"));
        var tokens = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "DesignTokens.xaml"));
        var wpfProduction = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "WpfUiProduction.xaml"));

        Assert.Contains("MediaVideoSourceConverter", media);
        Assert.Contains("UpdateMediaMetadataCommand", media);
        Assert.Contains("ReassignMediaCommand", media);
        Assert.Contains("FavoriteSelectedMediaCommand", media);
        Assert.Contains("AddMediaSourceCommand", media);
        Assert.Contains("UpdateMediaSourceCommand", media);
        Assert.Contains("DeleteMediaSourceCommand", media);
        Assert.Contains("StageRemoteBackupCommand", maintenance);
        Assert.Contains("RestoreStagedRemoteBackupCommand", maintenance);
        Assert.Contains("GscWpfUiRemoteRestoreButton", maintenance);
        Assert.Contains("GscWpfUiMediaBatchButton", media);
        Assert.Contains("Command=\"{Binding CommentSelectedMediaCommand}\"", media);
        Assert.Contains("GscDiagnosticHintBubble", trainer);
        Assert.Contains("GscDiagnosticHintText", trainer);
        Assert.DoesNotContain("下载后会先校验并安全解压，再创建当前游戏的工具绑定；旧版本不会被覆盖。\" Foreground=\"{DynamicResource GscInfoBrush}", trainer);
        Assert.Contains("x:Key=\"GscWpfUiRemoteRestoreButton\"", wpfProduction);
        Assert.Contains("x:Key=\"GscWpfUiMediaBatchButton\"", wpfProduction);
        Assert.Contains("HasPendingGameToolEntrySelection", trainer);
        Assert.Contains("ConfirmGameToolImportCommand", trainer);
        Assert.Contains("SelectedGameToolVersion", trainer);
        Assert.Contains("RequiresAdmin", trainer);
        Assert.Contains("TrainerReleasesLayout.RowDefinitions", trainerCode);
        Assert.Contains("x:Name=\"MediaInspectorScrollViewer\"", media);
        Assert.Contains("VerticalScrollBarVisibility=\"Auto\" HorizontalScrollBarVisibility=\"Disabled\"", media);
        Assert.Contains("MinHeight=\"0\" ClipToBounds=\"True\"", media);
        Assert.Contains("MinHeight=\"0\" ItemsSource=\"{Binding MediaInboxItems}\"", media);
        Assert.Contains("ReadDensityMetric(\"GscTableRowHeight\"", mediaCode);
        Assert.Contains("ReadDensityMetric(\"GscTableHeaderHeight\"", mediaCode);
        Assert.Contains("Setter Property=\"ColumnHeaderStyle\" Value=\"{StaticResource GscDataGridColumnHeaderStyle}\"", maintenance);
        Assert.DoesNotContain("FindVisualChildren", maintenanceCode);
        Assert.Contains("MediaInspectorScrollViewer.MaxHeight = showInspector && stack", mediaCode);
        Assert.Contains("MediaInspectorScrollViewer.IsVisibleChanged += OnMediaInspectorIsVisibleChanged", mediaCode);
        Assert.Contains("BasedOn=\"{StaticResource GscWorkspaceInspectorScrollViewer}\"", media);
        Assert.Contains("<DataTrigger Binding=\"{Binding SelectedMedia}\" Value=\"{x:Null}\">", media);
        Assert.Contains("MinHeight=\"96\" MaxHeight=\"160\"", maintenance);
        Assert.Contains("public Border TaskSummaryPanelElement => TaskSummaryPanel", taskCode);
        var taskView = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "TaskCenterView.xaml"));
        Assert.Contains("Style=\"{DynamicResource GscRedesignSectionCard}\" Padding=\"6,14\"", taskView);
        Assert.Contains("FontSize=\"26\" FontWeight=\"SemiBold\"", taskView);
        Assert.Contains("Foreground=\"{DynamicResource GscWarningBrush}\" FontSize=\"26\"", taskView);
        Assert.Contains("运行、失败、取消和完成", taskView);
        Assert.DoesNotContain("x:Key=\"TaskMetricCard\"", taskView);
        Assert.Contains("x:Name=\"TaskDetailScrollViewer\"", taskView);
        Assert.Contains("Text=\"{Binding TaskSearchText, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged}\"", taskView);
        Assert.Contains("ToolTip=\"搜索任务、游戏或错误\"", taskView);
        Assert.DoesNotContain("SelectedIndex=\"0\"", taskView);
        Assert.Contains("x:Name=\"TaskStatusFilterComboBox\"", taskView);
        Assert.Contains("x:Name=\"TaskGameFilterComboBox\"", taskView);
        Assert.Contains("x:Name=\"TaskTypeFilterComboBox\"", taskView);
        Assert.DoesNotContain("SelectionChanged=\"OnTaskFilterSelectionChanged\"", taskView);
        Assert.DoesNotContain("Dispatcher.BeginInvoke(DispatcherPriority.DataBind", taskCode);
        Assert.Contains("TaskGameFilter, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged, TargetNullValue=全部, FallbackValue=全部", taskView);
        Assert.Contains("TaskTypeFilter, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged, TargetNullValue=全部, FallbackValue=全部", taskView);
        Assert.Contains("TaskDetailScrollViewer.MaxHeight = showInspector", taskCode);
        Assert.Contains("var wideInspectorMaxHeight = Math.Max(160d, Math.Min(420d, availableHeight * 0.55d));", taskCode);
        Assert.Contains("VerticalScrollBarVisibility=\"Auto\" HorizontalScrollBarVisibility=\"Disabled\"", taskView);
        Assert.Contains("var workspaceContentWidth = DetailsTabControl.ActualWidth > 0", workspaceCode);
        Assert.Contains("var stackGameHeaderActions = workspaceContentWidth < 1180", workspaceCode);
        Assert.Contains("ProductionShellView.ApplyResponsiveLayout(width, height)", workspaceCode);
        var productionShellCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "AcrylicProductionShellView.xaml.cs"));
        Assert.Contains("view.ApplyResponsiveLayout(width, height)", productionShellCode);
        Assert.Contains("x:Key=\"GscRedesignWorkspaceTabControl\"", redesign);
        Assert.Contains("HorizontalScrollBarVisibility=\"Auto\"", redesign);
        Assert.Contains("x:Key=\"GscRedesignWorkspaceTabItem\"", redesign);
        Assert.Contains("HorizontalContentAlignment\" Value=\"Stretch\"", redesign);
        Assert.Contains("VerticalContentAlignment\" Value=\"Stretch\"", redesign);
        Assert.Contains("CornerRadius=\"12\"", redesign);
        Assert.Contains("Stroke=\"{DynamicResource GscOnAccentTextBrush}\"", tokens);
        Assert.Contains("ScrollViewer.VerticalScrollBarVisibility=\"Auto\"", dashboard);
        Assert.Contains("Property=\"ScrollViewer.VerticalScrollBarVisibility\" Value=\"Auto\"", trainer);
        Assert.Contains("VerticalScrollBarVisibility=\"Auto\"", overview);
        Assert.Contains("BasedOn=\"{StaticResource GscRedesignWorkspaceTabControl}\"", saves);
        Assert.Contains("BasedOn=\"{StaticResource GscRedesignWorkspaceTabControl}\"", media);
        Assert.Contains("BasedOn=\"{StaticResource GscRedesignWorkspaceTabControl}\"", maintenance);
        Assert.Contains("BasedOn=\"{StaticResource GscRedesignWorkspaceTabControl}\"", trainer);
        Assert.Contains("GscCheckBox", saves);
        foreach (var view in new[] { overview, saves, trainer, media, maintenance })
        {
            Assert.DoesNotContain("Background=\"#", view);
            Assert.DoesNotContain("Foreground=\"#", view);
            Assert.Contains("DynamicResource Gsc", view);
        }
        Assert.DoesNotContain("BlurEffect", media + maintenance + trainer);
    }

    [Fact]
    public void DemoVisualVocabularyAndWorkspaceStretchContractRemainAvailable()
    {
        var repositoryRoot = FindRepositoryRoot();
        var redesign = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "Redesign.xaml"));
        var dashboard = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml"));
        var productionShell = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "AcrylicProductionShellView.xaml"));
        var ambient = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Controls", "AmbientMaterialLayer.xaml"));
        var ambientCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Controls", "AmbientMaterialLayer.xaml.cs"));
        var overview = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "OverviewView.xaml"));
        Assert.Contains("x:Key=\"GscReadingCardStyle\"", redesign);
        Assert.Contains("x:Key=\"GscSubCardStyle\"", redesign);
        Assert.Contains("x:Key=\"GscShellStyle\"", redesign);
        Assert.Contains("x:Key=\"GscPageTitleStyle\"", redesign);
        Assert.Contains("x:Key=\"GscSectionTitleStyle\"", redesign);
        Assert.Contains("x:Key=\"GscCaptionStyle\"", redesign);
        Assert.Contains("x:Key=\"GscBodyStyle\"", redesign);
        Assert.Contains("x:Name=\"ProductionShellView\"", dashboard);
        Assert.Contains("x:Name=\"DemoShell\" Margin=\"0\"", productionShell);
        Assert.Contains("x:Name=\"MainPageHost\"", productionShell);
        Assert.Contains("x:Name=\"PageHost\"", productionShell);
        Assert.Contains("x:Name=\"ShellAmbientMaterialLayer\"", productionShell);
        var shellAmbientStart = productionShell.IndexOf("x:Name=\"ShellAmbientMaterialLayer\"", StringComparison.Ordinal);
        var shellAmbientEnd = productionShell.IndexOf("/>", shellAmbientStart, StringComparison.Ordinal);
        var shellAmbientMarkup = productionShell.Substring(shellAmbientStart, shellAmbientEnd - shellAmbientStart);
        Assert.Contains("Grid.Column=\"0\"", shellAmbientMarkup);
        Assert.Contains("Grid.ColumnSpan=\"2\"", shellAmbientMarkup);
        Assert.Contains("Grid.RowSpan=\"2\"", shellAmbientMarkup);
        Assert.Contains("CornerRadius=\"0\"", shellAmbientMarkup);
        Assert.Contains("UseSelectedGameBackground=\"False\"", shellAmbientMarkup);
        Assert.DoesNotContain("ShowLeftGlow", shellAmbientMarkup);
        Assert.Contains("GscShellAmbientOpacity", productionShell);
        Assert.Contains("IsShellLayer=\"True\"", productionShell);
        Assert.Contains("GscSidebarMaterialBrush", productionShell);
        Assert.Contains("x:Name=\"SidebarSurface\"", productionShell);
        Assert.Contains("Property=\"CornerRadius\" Value=\"{StaticResource GscGeometryCornerHeader}\"", redesign);
        Assert.Contains("x:Name=\"FooterSurface\"", productionShell);
        Assert.Contains("CornerRadius=\"0\"", productionShell);
        Assert.Contains("x:Name=\"SidebarLayout\"", productionShell);
        Assert.Contains("Background=\"{DynamicResource GscSidebarMaterialBrush}\"", productionShell);
        Assert.DoesNotContain("SidebarSeamMaterial", productionShell);
        Assert.DoesNotContain("GscSidebarSeamBrush", productionShell);
        Assert.DoesNotContain("BorderThickness=\"0,0,1,0\"", productionShell);
        Assert.Contains("AmbientMaterialLayer", ambient);
        Assert.Contains("GscAmbientPageOpacity", ambient);
        Assert.Contains("GscAmbientWideWashBrush", ambient);
        Assert.Contains("GameBackgroundAmbientWash", ambient);
        Assert.Contains("x:Name=\"MaterialChrome\"", ambient);
        Assert.Contains("CornerRadius=\"{Binding CornerRadius", ambient);
        Assert.Contains("CornerRadiusProperty", ambientCode);
        Assert.Contains("UseSelectedGameBackground", ambientCode);
        Assert.Contains("IsShellLayer", ambientCode);
        Assert.Contains("<Rectangle", ambient);
        Assert.DoesNotContain("RadialGradientBrush", ambient);
        Assert.DoesNotContain("BlurEffect", ambient);
        Assert.Contains("GscGlassHighlightBrush", productionShell);
        Assert.Contains("x:Name=\"OverviewTodayHeroCard\"", overview);
        var heroMarkup = overview.Substring(overview.IndexOf("x:Name=\"OverviewTodayHeroCard\"", StringComparison.Ordinal));
        Assert.Contains("Style=\"{DynamicResource GscRedesignSectionCard}\"", heroMarkup);
        Assert.DoesNotContain("GscAmbientWideWashBrush", heroMarkup);
        Assert.DoesNotContain("Margin=\"-112", heroMarkup);
        Assert.Contains("<ui:AmbientMaterialLayer", overview);
        Assert.Contains("x:Key=\"GscButtonStyle\"", redesign);
        Assert.Contains("x:Key=\"GscPrimaryButtonStyle\"", redesign);
        Assert.Contains("x:Key=\"GscTabControlStyle\"", redesign);
        Assert.Contains("HorizontalAlignment\" Value=\"Stretch\"", redesign);
        Assert.Contains("VerticalAlignment\" Value=\"Stretch\"", redesign);

        foreach (var viewName in new[] { "SaveCenterView.xaml", "TrainerCenterView.xaml", "MediaCenterView.xaml", "MaintenanceView.xaml" })
        {
            var view = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", viewName));
            Assert.Contains("HorizontalContentAlignment\" Value=\"Stretch\"", view);
            Assert.Contains("VerticalContentAlignment\" Value=\"Stretch\"", view);
            Assert.Contains("<ui:AmbientMaterialLayer", view);
        }
        var task = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "TaskCenterView.xaml"));
        Assert.Contains("<ui:AmbientMaterialLayer", task);
    }

    [LegacyProductionUiBaselineFact]
    public void MaintenanceWorkspaceReflowsHealthCardsAndMappingEditor()
    {
        var repositoryRoot = FindRepositoryRoot();
        var maintenance = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MaintenanceView.xaml"));
        var maintenanceCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MaintenanceView.xaml.cs"));

        Assert.Contains("x:Name=\"MaintenanceDiagnosticsActionCard\"", maintenance);
        Assert.Contains("x:Name=\"DiagnosticHealthCard\"", maintenance);
        Assert.Contains("Text=\"诊断操作\"", maintenance);
        Assert.Contains("x:Name=\"DiagnosticHealthPanel\"", maintenance);
        Assert.Contains("x:Name=\"ProcessMappingEditor\"", maintenance);
        Assert.Contains("x:Name=\"ProcessMappingExecutableTextBox\"", maintenance);
        Assert.Contains("x:Name=\"ProcessMappingTargetGameComboBox\"", maintenance);
        Assert.Contains("Width=\"240\"", maintenance);
        Assert.Contains("Command=\"{Binding SaveProcessMappingCommand}\"", maintenance);
        Assert.Contains("DiagnosticHealthPanel.Columns = width >= 980 ? 4 : width >= 680 ? 2 : 1", maintenanceCode);
        var healthCardIndex = maintenance.IndexOf("x:Name=\"DiagnosticHealthCard\"", StringComparison.Ordinal);
        var environmentCardIndex = maintenance.IndexOf("x:Name=\"EnvironmentCheckCard\"", StringComparison.Ordinal);
        var actionCardIndex = maintenance.IndexOf("x:Name=\"MaintenanceDiagnosticsActionCard\"", StringComparison.Ordinal);
        Assert.True(healthCardIndex >= 0 && healthCardIndex < environmentCardIndex && environmentCardIndex < actionCardIndex);
        Assert.Contains("Text=\"Rclone\"", maintenance);
        Assert.Contains("Text=\"数据与备份目录\"", maintenance);
        Assert.Contains("Text=\"媒体目录\"", maintenance);
        Assert.Contains("Text=\"设备状态\"", maintenance);
        Assert.Contains("var stackProcessEditor = width < 720", maintenanceCode);
        Assert.Contains("ProcessMappingEditorCompactRow.Height = stackProcessEditor", maintenanceCode);
    }

    [LegacyProductionUiBaselineFact]
    public void MaintenanceDiagnosticsActionsUseDemoCardWithoutDroppingCommands()
    {
        var repositoryRoot = FindRepositoryRoot();
        var maintenancePath = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MaintenanceView.xaml");
        var document = XDocument.Parse(File.ReadAllText(maintenancePath));
        var xamlNamespace = XNamespace.Get("http://schemas.microsoft.com/winfx/2006/xaml");
        var actionCard = document.Descendants()
            .Single(element => element.Attribute(xamlNamespace + "Name")?.Value == "MaintenanceDiagnosticsActionCard");

        Assert.Equal("Border", actionCard.Name.LocalName);
        Assert.Contains(actionCard.Descendants().Where(element => element.Name.LocalName == "TextBlock"),
            element => element.Attribute("Text")?.Value == "诊断操作");

        var actionRow = actionCard.Descendants()
            .Single(element => element.Name.LocalName == "WrapPanel" && element.Attribute("Grid.Row")?.Value == "1");
        var commands = actionCard.Descendants()
            .Where(element => element.Name.LocalName == "Button")
            .Select(element => element.Attribute("Command")?.Value)
            .ToArray();

        Assert.Equal(16, commands.Length);
        Assert.Contains("{Binding RefreshDiagnosticsCommand}", commands);
        Assert.Contains("{Binding CopyDiagnosticsCommand}", commands);
        Assert.Contains("{Binding CreateDiagnosticsPackageCommand}", commands);
        Assert.Contains("{Binding CopyMaintenanceReportCommand}", commands);
        Assert.Contains("{Binding ExportMaintenanceReportCommand}", commands);
        Assert.Contains("{Binding OpenDataDirectoryCommand}", commands);
        Assert.Contains("{Binding OpenBackupDirectoryCommand}", commands);
        Assert.Contains("{Binding OpenMediaDirectoryCommand}", commands);
        Assert.Contains("{Binding OpenWorkerLogCommand}", commands);
        Assert.Contains("{Binding RunIntegrityCheckCommand}", commands);
        Assert.Contains("{Binding CreateMetadataBackupCommand}", commands);
        Assert.Contains("{Binding RestoreMetadataBackupCommand}", commands);
        Assert.Contains("{Binding RebuildRepositoryCommand}", commands);
        Assert.Contains("{Binding RunPathRemapCommand}", commands);
        Assert.Contains("{Binding ReconcileTasksCommand}", commands);
        Assert.Contains("{Binding ExitSafeModeCommand}", commands);
        // The common row keeps the primary diagnostic actions visible; the low-frequency
        // directory/integrity/metadata commands live in shared Expanders inside the same
        // card, so the full 16-command surface remains intact.
        Assert.Equal(5, actionRow.Descendants().Count(element => element.Name.LocalName == "Button"));
    }

    [Fact]
    public void MaintenanceProcessMappingEditorUsesDemoWidthAndStacksAtNarrowWidth()
    {
        Exception? exception = null;
        var wideTargetWidth = -1d;
        var wideTargetRow = -1;
        var wideTargetColumn = -1;
        var wideCompactRowType = GridUnitType.Auto;
        var narrowTargetUnitType = GridUnitType.Pixel;
        var narrowTargetRow = -1;
        var narrowTargetSpan = -1;
        var narrowActionRow = -1;

        var thread = new Thread(() =>
        {
            try
            {
                var view = new MaintenanceView();
                var viewType = typeof(MaintenanceView);
                var editor = (Grid)viewType.GetField("ProcessMappingEditor", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var targetColumn = (ColumnDefinition)viewType.GetField("ProcessMappingTargetColumn", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var target = (ComboBox)viewType.GetField("ProcessMappingTargetGameComboBox", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var action = (GameSaveCenter.Playnite.Controls.Button)viewType.GetField("ProcessMappingSaveButton", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;

                view.ApplyResponsiveLayout(1100, 700);
                wideTargetWidth = targetColumn.Width.Value;
                wideTargetRow = Grid.GetRow(target);
                wideTargetColumn = Grid.GetColumn(target);
                wideCompactRowType = editor.RowDefinitions[1].Height.GridUnitType;

                view.ApplyResponsiveLayout(650, 700);
                narrowTargetUnitType = targetColumn.Width.GridUnitType;
                narrowTargetRow = Grid.GetRow(target);
                narrowTargetSpan = Grid.GetColumnSpan(target);
                narrowActionRow = Grid.GetRow(action);
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
        Assert.Equal(240, wideTargetWidth);
        Assert.Equal(0, wideTargetRow);
        Assert.Equal(2, wideTargetColumn);
        Assert.Equal(GridUnitType.Pixel, wideCompactRowType);
        Assert.Equal(GridUnitType.Star, narrowTargetUnitType);
        Assert.Equal(1, narrowTargetRow);
        Assert.Equal(3, narrowTargetSpan);
        Assert.Equal(1, narrowActionRow);
    }

    [LegacyProductionUiBaselineFact]
    public void MediaInspectorStacksBeforeItsEditingControlsAreCompressed()
    {
        var repositoryRoot = FindRepositoryRoot();
        var media = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MediaCenterView.xaml"));
        var mediaCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MediaCenterView.xaml.cs"));

        Assert.Contains("x:Name=\"MediaInspectorPanel\"", media);
        Assert.Contains("x:Name=\"MediaPreviewPanel\"", media);
        Assert.Contains("x:Name=\"MediaMetadataPanel\"", media);
        Assert.Contains("Property=\"EnableRowVirtualization\" Value=\"True\"", media);
        Assert.Contains("Property=\"EnableRowVirtualization\" Value=\"True\"", media);
        Assert.Contains("Text=\"{Binding MediaSummary.TotalSizeDisplay, Mode=OneWay}\"", media);
        Assert.DoesNotContain("MediaSummary.TotalSizeDisplay, Mode=TwoWay", media);
        Assert.Contains("public Border MediaSummaryPanelElement => MediaSummaryPanel", mediaCode);
        Assert.Contains("Style=\"{DynamicResource GscRedesignSectionCard}\"", media);
        Assert.DoesNotContain("var compactHeight = height < 760", mediaCode);
        Assert.Contains("var stack = width < 1080", mediaCode);
        Assert.Contains("MediaPreviewPanel.Margin = new Thickness(0, 14, 0, 14)", mediaCode);
        // Task book section 11: the current-game media inspector must keep the demo
        // details-first order (媒体详情 -> 文件名/路径 -> 预览 -> 收藏) so the preview
        // is never squeezed to the bottom of the card.
        var detailsTitle = media.IndexOf("Text=\"媒体详情\"", StringComparison.Ordinal);
        var fileNameLine = media.IndexOf("SelectedMedia.FileName, TargetNullValue=未选择媒体", StringComparison.Ordinal);
        var previewPanel = media.IndexOf("x:Name=\"MediaPreviewPanel\"", StringComparison.Ordinal);
        var favoriteToggle = media.IndexOf("Content=\"收藏\" OnContent=\"开\"", StringComparison.Ordinal);
        Assert.True(detailsTitle >= 0 && fileNameLine >= 0 && previewPanel >= 0 && favoriteToggle >= 0,
            "媒体中心 Inspector 缺少媒体详情、文件名或预览元素。");
        Assert.True(detailsTitle < fileNameLine && fileNameLine < previewPanel && previewPanel < favoriteToggle,
            "媒体中心 Inspector 顺序必须为 媒体详情 -> 文件名/路径 -> 预览 -> 收藏。");
        // Inspector width converged to the shared token (UI-152/UI-153): the
        // MediaCenter column must reference GscInspectorWidth, and the token
        // value must stay within the 350-380 DIP contract.
        Assert.Contains("Width=\"{StaticResource GscInspectorWidth}\"", media);
        var tokens = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "DesignTokens.xaml"));
        Assert.Contains("x:Key=\"GscInspectorWidth\">360</GridLength>", tokens);
    }

    [Fact]
    public void MediaSummaryStripFollowsTheDemoMetricRhythm()
    {
        var repositoryRoot = FindRepositoryRoot();
        var media = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MediaCenterView.xaml"));

        // The media center keeps the Demo's single metric strip: four equal
        // metric columns separated by auto-sized divider slots, 26px values,
        // and compact captions.
        Assert.Contains("x:Name=\"MediaSummaryPanel\" Grid.Row=\"0\" Style=\"{DynamicResource GscRedesignSectionCard}\"", media);
        Assert.Contains("<Rectangle Grid.Column=\"1\" Width=\"1\" Fill=\"{DynamicResource GscTableDividerBrush}\"", media);
        Assert.Contains("<Rectangle Grid.Column=\"3\" Width=\"1\" Fill=\"{DynamicResource GscTableDividerBrush}\"", media);
        Assert.Contains("<Rectangle Grid.Column=\"5\" Width=\"1\" Fill=\"{DynamicResource GscTableDividerBrush}\"", media);
        Assert.Contains("<StackPanel Grid.Column=\"2\" Margin=\"14,2,14,0\">", media);
        Assert.Contains("<StackPanel Grid.Column=\"4\" Margin=\"14,2,14,0\">", media);
        Assert.Contains("<StackPanel Grid.Column=\"6\" Margin=\"14,2,14,0\">", media);
        var summaryStart = media.IndexOf("x:Name=\"MediaSummaryPanel\"", StringComparison.Ordinal);
        var summaryEnd = media.IndexOf("</Border>", summaryStart, StringComparison.Ordinal);
        var summary = media.Substring(summaryStart, summaryEnd - summaryStart);
        var mediaColumns = Regex.Matches(summary, "<ColumnDefinition Width=\"([^\"]+)\"/>")
            .Cast<Match>()
            .Select(match => match.Groups[1].Value)
            .ToArray();
        Assert.Equal(new[] { "*", "Auto", "*", "Auto", "*", "Auto", "*" }, mediaColumns);
        Assert.Equal(3, Regex.Matches(summary, "<Rectangle Grid.Column=\"[135]\" Width=\"1\"").Count);
        Assert.DoesNotMatch("<Rectangle Grid.Column=\"[0246]\"", summary);
        Assert.DoesNotContain("GscRedesignMetricBorder", media);
        Assert.Contains("Text=\"{Binding MediaSummary.TotalCount, Mode=OneWay}\" FontSize=\"26\" FontWeight=\"SemiBold\"", media);
        Assert.Contains("Text=\"{Binding MediaSummary.ScreenshotCount, Mode=OneWay}\"", media);
        Assert.Contains("Text=\"{Binding MediaSummary.VideoCount, Mode=OneWay}\"", media);
        Assert.Contains("Text=\"{Binding MediaSummary.TotalSizeDisplay, Mode=OneWay}\" FontSize=\"26\" FontWeight=\"SemiBold\"", media);
        Assert.Contains("Text=\"归档占用 · 目录可访问\"", media);
        Assert.Contains("Text=\"{Binding MediaSummary.FavoriteCount, Mode=OneWay}\" FontSize=\"26\" FontWeight=\"SemiBold\"", media);
        Assert.Contains("Text=\"收藏 · 支持批量收藏与备注\"", media);
        Assert.Contains("Text=\"{Binding MediaInboxCountDisplay, Mode=OneWay}\" Foreground=\"{DynamicResource GscWarningBrush}\"", media);
        Assert.Contains("Text=\"{Binding MediaInboxCountCaption, Mode=OneWay}\"", media);
        Assert.DoesNotContain("MediaSummary.TotalCount, Mode=TwoWay", media);
        Assert.DoesNotContain("MediaSummary.FavoriteCount, Mode=TwoWay", media);
    }

    [Fact]
    public void MediaCurrentActionsReserveACompactDetailsLane()
    {
        Exception? exception = null;
        var narrowBatchRow = -1;
        var narrowBatchColumn = -1;
        var narrowDetailsRow = -1;
        var narrowDetailsColumn = -1;
        var wideBatchRow = -1;
        var wideBatchColumn = -1;
        var wideDetailsRow = -1;
        var wideDetailsColumn = -1;

        var thread = new Thread(() =>
        {
            try
            {
                var view = new MediaCenterView();
                var viewType = typeof(MediaCenterView);
                var list = (ListBox)viewType.GetField("MediaGrid", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var batch = (WrapPanel)viewType.GetField("MediaCurrentBatchActions", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var details = (GameSaveCenter.Playnite.Controls.Button)viewType.GetField("MediaCompactDetailsButton", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var selected = new object();
                list.ItemsSource = new[] { selected };
                list.SelectedItem = selected;

                view.ApplyResponsiveLayout(900, 640);
                narrowBatchRow = Grid.GetRow(batch);
                narrowBatchColumn = Grid.GetColumn(batch);
                narrowDetailsRow = Grid.GetRow(details);
                narrowDetailsColumn = Grid.GetColumn(details);

                view.ApplyResponsiveLayout(1200, 720);
                wideBatchRow = Grid.GetRow(batch);
                wideBatchColumn = Grid.GetColumn(batch);
                wideDetailsRow = Grid.GetRow(details);
                wideDetailsColumn = Grid.GetColumn(details);
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
        Assert.Equal(1, narrowBatchRow);
        Assert.Equal(0, narrowBatchColumn);
        Assert.Equal(1, narrowDetailsRow);
        Assert.Equal(1, narrowDetailsColumn);
        Assert.Equal(0, wideBatchRow);
        Assert.Equal(1, wideBatchColumn);
        Assert.Equal(0, wideDetailsRow);
        Assert.Equal(1, wideDetailsColumn);

        var repositoryRoot = FindRepositoryRoot();
        var mediaPath = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MediaCenterView.xaml");
        var media = XDocument.Parse(File.ReadAllText(mediaPath));
        var xamlName = XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml");
        var actionRow = media.Descendants().Single(element => element.Attribute(xamlName)?.Value == "MediaCurrentActionRow");
        Assert.Equal(2, actionRow.Descendants().Count(element => element.Name.LocalName == "RowDefinition"));
        Assert.NotNull(actionRow.Descendants().SingleOrDefault(element => element.Attribute(xamlName)?.Value == "MediaCurrentActionHint"));
        Assert.NotNull(actionRow.Descendants().SingleOrDefault(element => element.Attribute(xamlName)?.Value == "MediaCurrentBatchActions"));
        Assert.Contains("FavoriteSelectedMediaCommand", File.ReadAllText(mediaPath));
        Assert.Contains("UnfavoriteSelectedMediaCommand", File.ReadAllText(mediaPath));
        Assert.Contains("CommentSelectedMediaCommand", File.ReadAllText(mediaPath));
    }

    [LegacyProductionUiBaselineFact]
    public void DemoPhaseTwoLayoutKeepsNaturalFormsAndDesktopInspectors()
    {
        var repositoryRoot = FindRepositoryRoot();
        var saves = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "SaveCenterView.xaml"));
        var trainers = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "TrainerCenterView.xaml"));
        var maintenance = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MaintenanceView.xaml"));
        var dashboardCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml.cs"));
        var maintenanceCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MaintenanceView.xaml.cs"));

        Assert.Contains("MaxWidth=\"{StaticResource GscFormMaxWidth}\" HorizontalAlignment=\"Left\"", saves);
        // UI-170: the import-confirmation card stretches to fill the available
        // width (capped at 980) instead of shrinking to its natural width.
        Assert.Contains("MaxWidth=\"980\" HorizontalAlignment=\"Stretch\" VerticalAlignment=\"Top\"", trainers);
        Assert.Contains("MaxWidth=\"1050\" HorizontalAlignment=\"Left\"", maintenance);
        Assert.Contains("var stackOverview = workspaceContentWidth < 1200", dashboardCode);
        Assert.Contains("var stackDiagnostics = width < 1120", maintenanceCode);
        Assert.Contains("var stackDevice = width < 1180", maintenanceCode);
        Assert.DoesNotContain("width < 1360", maintenanceCode);
    }

    [LegacyProductionUiBaselineFact]
    public void TrainerWorkspaceStacksVirtualizedPanesBeforeTheirControlsBecomeUnreadable()
    {
        var repositoryRoot = FindRepositoryRoot();
        var trainer = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "TrainerCenterView.xaml"));
        var codeBehind = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "TrainerCenterView.xaml.cs"));

        Assert.Contains("x:Name=\"TrainerToolsSettingsScrollViewer\"", trainer);
        Assert.Contains("VirtualizingPanel.VirtualizationMode=\"Recycling\"", trainer);
        Assert.Contains("x:Name=\"TrainerCatalogResultsPanel\"", trainer);
        Assert.Contains("x:Name=\"TrainerCatalogReleasesPanel\"", trainer);
        Assert.Contains("x:Name=\"TrainerReleasesLayout\"", trainer);
        Assert.Contains("x:Name=\"TrainerReleaseInfoPanel\"", trainer);
        Assert.Contains("var stackReleases = width < 1080", codeBehind);
        Assert.Contains("Grid.SetColumnSpan(TrainerCatalogReleasesPanel, stackReleases ? 3 : 1)", codeBehind);
        Assert.Contains("Grid.SetRow(TrainerReleaseInfoPanel, stackReleases ? 1 : 0)", codeBehind);
        Assert.Contains("x:Name=\"TrainerReleaseInfoScrollViewer\"", trainer);
        Assert.Contains("TrainerReleaseInfoScrollViewer.MaxHeight = stackReleases", codeBehind);
        Assert.Contains("var releaseInspectorHeight = Math.Max(160, Math.Min(420, releasesHeight - tableMinHeight - 10))", codeBehind);
    }

    [LegacyProductionUiBaselineFact]
    public void TrainerCompactInspectorDefaultsToDetailsButtonAndToggleOpen()
    {
        Exception? exception = null;
        var inspectorCollapsed = false;
        var buttonVisible = false;
        var opened = false;

        var thread = new Thread(() =>
        {
            try
            {
                var view = new TrainerCenterView();
                var viewType = typeof(TrainerCenterView);
                var list = (ListBox)viewType.GetField("TrainerToolsList", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var inspector = (ScrollViewer)viewType.GetField("TrainerToolsSettingsScrollViewer", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var button = (GameSaveCenter.Playnite.Controls.Button)viewType.GetField("TrainerToolsCompactDetailsButton", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var selected = new object();
                list.ItemsSource = new[] { selected };
                list.SelectedItem = selected;

                view.ApplyResponsiveLayout(1024, 640);
                inspectorCollapsed = inspector.Visibility == Visibility.Collapsed;
                buttonVisible = button.Visibility == Visibility.Visible;

                viewType.GetMethod("OnTrainerToolsCompactDetailsClick", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(view, new object[] { button, new RoutedEventArgs() });
                opened = inspector.Visibility == Visibility.Visible && ((string)button.Content).Contains("收起");
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
        Assert.True(inspectorCollapsed);
        Assert.True(buttonVisible);
        Assert.True(opened);
    }

    [LegacyProductionUiBaselineFact]
    public void TrainerInspectorRestoresAfterCompactResize()
    {
        Exception? exception = null;
        var wideVisible = false;
        var compactCollapsed = false;
        var restoredVisible = false;
        var restoredButtonHidden = false;

        var thread = new Thread(() =>
        {
            try
            {
                var view = new TrainerCenterView();
                var viewType = typeof(TrainerCenterView);
                var list = (ListBox)viewType.GetField("TrainerToolsList", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var inspector = (ScrollViewer)viewType.GetField("TrainerToolsSettingsScrollViewer", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var button = (GameSaveCenter.Playnite.Controls.Button)viewType.GetField("TrainerToolsCompactDetailsButton", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var selected = new object();
                list.ItemsSource = new[] { selected };
                list.SelectedItem = selected;

                view.ApplyResponsiveLayout(1280, 800);
                wideVisible = inspector.Visibility == Visibility.Visible;

                view.ApplyResponsiveLayout(1024, 640);
                compactCollapsed = inspector.Visibility == Visibility.Collapsed;

                view.ApplyResponsiveLayout(1280, 800);
                restoredVisible = inspector.Visibility == Visibility.Visible;
                restoredButtonHidden = button.Visibility == Visibility.Collapsed;
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
        Assert.True(wideVisible);
        Assert.True(compactCollapsed);
        Assert.True(restoredVisible);
        Assert.True(restoredButtonHidden);
    }

    [Fact]
    public void TrainerCatalogSearchRowStacksButtonsBelowTheSearchBoxSoNarrowWindowsDoNotClip()
    {
        var repositoryRoot = FindRepositoryRoot();
        var trainer = XDocument.Parse(File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "TrainerCenterView.xaml")));

        var searchCard = trainer.Descendants().Single(element =>
            element.Name.LocalName == "Border"
            && element.Attribute("MaxWidth")?.Value == "1080"
            && element.Ancestors().Any(ancestor =>
                ancestor.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value == "PanelCatalog"
                || ancestor.Name.LocalName == "TabItem" && ancestor.Attribute("Header")?.Value == "FLiNG 在线库"));
        Assert.Equal("Stretch", searchCard.Attribute("HorizontalAlignment")?.Value);

        var searchGrid = searchCard.Descendants().First(element => element.Name.LocalName == "Grid");
        var rows = searchGrid.Descendants().Where(element => element.Name.LocalName == "RowDefinition").ToList();
        Assert.Equal(2, rows.Count);
        Assert.All(rows, row => Assert.Equal("Auto", row.Attribute("Height")?.Value));

        var searchBox = searchGrid.Descendants().Single(element => element.Name.LocalName == "TextBox");
        Assert.Equal("TrainerSearchTextBox", searchBox.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value);
        Assert.Equal("680", searchBox.Attribute("Width")?.Value);
        Assert.Equal("0", searchBox.Attribute("MinWidth")?.Value);
        Assert.Equal("680", searchBox.Attribute("MaxWidth")?.Value);
        Assert.Contains("TrainerSearchText", searchBox.Attribute("Text")?.Value ?? string.Empty);

        var buttonRow = searchGrid.Descendants().Single(element =>
            element.Name.LocalName == "WrapPanel" && element.Attribute("Grid.Row")?.Value == "1");
        var buttons = buttonRow.Descendants().Where(element => element.Name.LocalName == "Button").ToList();
        Assert.Equal(2, buttons.Count);
        Assert.Contains(buttons, button => (button.Attribute("Command")?.Value ?? string.Empty).Contains("SearchTrainerCatalogCommand"));
        Assert.Contains(buttons, button => (button.Attribute("Command")?.Value ?? string.Empty).Contains("SyncTrainerCatalogCommand"));
    }

    [Fact]
    public void TrainerCatalogSelectionLoadsReleasesInTheExtractedWorkspace()
    {
        var repositoryRoot = FindRepositoryRoot();
        var trainerPath = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "TrainerCenterView.xaml");
        var trainerCodePath = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "TrainerCenterView.xaml.cs");
        var trainer = File.ReadAllText(trainerPath);
        var trainerCode = File.ReadAllText(trainerCodePath);

        Assert.Contains("SelectedItem=\"{Binding SelectedTrainerCatalogItem}\" SelectionChanged=\"OnTrainerCatalogSelectionChanged\"", trainer);
        Assert.Contains("LoadTrainerReleasesCommand.CanExecute(null)", trainerCode);
        Assert.Contains("LoadTrainerReleasesCommand.Execute(null)", trainerCode);
    }

    [Fact]
    public void TrainerDownloadFeedbackKeepsStableRequestContextAndOffersSafeCancellation()
    {
        var repositoryRoot = FindRepositoryRoot();
        var trainerPath = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "TrainerCenterView.xaml");
        var trainerCodePath = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "ViewModels", "DashboardViewModel.cs");
        var trainer = File.ReadAllText(trainerPath);
        var trainerCode = File.ReadAllText(trainerCodePath);

        var downloadStart = trainerCode.IndexOf("private async Task DownloadTrainerAsync", StringComparison.Ordinal);
        var cancelStart = trainerCode.IndexOf("private async Task CancelTrainerDownloadAsync", downloadStart, StringComparison.Ordinal);
        var downloadCode = trainerCode.Substring(downloadStart, cancelStart - downloadStart);

        Assert.Contains("TrainerDownloadStatus", trainer);
        Assert.Contains("TrainerDownloadNextStep", trainer);
        Assert.Contains("Value=\"{Binding TrainerDownloadProgress, Mode=OneWay}\"", trainer);
        Assert.Contains("CancelTrainerDownloadCommand", trainer);
        Assert.Contains("var gameId = game.PlayniteId", trainerCode);
        Assert.Contains("var catalogId = catalog.CatalogId", trainerCode);
        Assert.Contains("var releaseId = release.ReleaseId", trainerCode);
        Assert.Contains("PlayniteId=gameId,CatalogId=catalogId,ReleaseId=releaseId", downloadCode);
        Assert.Contains("MessageTypes.CancelTask", trainerCode);
        Assert.Contains("FLING_DOWNLOAD_FORBIDDEN", trainerCode);
        Assert.Contains("FLING_DOWNLOAD_INVALID", trainerCode);
        Assert.DoesNotContain("Process.Start", downloadCode);
    }

    [Fact]
    public void DashboardLargeScrollableControlsStayInsideFiniteGridLayouts()
    {
        var repositoryRoot = FindRepositoryRoot();
        var dashboard = XDocument.Parse(File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml")));
        var largeControls = dashboard.Descendants()
            .Where(element => element.Name.LocalName is "DataGrid" or "ListBox")
            .ToList();

        Assert.NotEmpty(largeControls);
        foreach (var control in largeControls)
        {
            // Item templates may legitimately use a StackPanel for two lines of text, but a
            // scrolling control itself must not inherit infinite height from a StackPanel or an
            // outer ScrollViewer. Its direct layout path must retain a finite Grid measurement.
            Assert.DoesNotContain(control.Ancestors(), ancestor => ancestor.Name.LocalName == "StackPanel");
            Assert.DoesNotContain(control.Ancestors(), ancestor => ancestor.Name.LocalName == "ScrollViewer");
            Assert.Contains(control.Ancestors(), ancestor => ancestor.Name.LocalName == "Grid");

            if (control.Name.LocalName == "DataGrid")
            {
                Assert.Equal("{StaticResource GscDataGrid}", control.Attribute("Style")?.Value);
                continue;
            }

            Assert.Equal("True", control.Attribute("VirtualizingPanel.IsVirtualizing")?.Value);
            Assert.Equal("Recycling", control.Attribute("VirtualizingPanel.VirtualizationMode")?.Value);
            Assert.Equal("True", control.Attribute("ScrollViewer.CanContentScroll")?.Value);
            Assert.Equal("Auto", control.Attribute("ScrollViewer.VerticalScrollBarVisibility")?.Value);
            Assert.Equal("Disabled", control.Attribute("ScrollViewer.HorizontalScrollBarVisibility")?.Value);
        }
    }

    [LegacyProductionUiBaselineFact]
    public void AttentionActionsExposeAnAccessibleExplanationPath()
    {
        var repositoryRoot = FindRepositoryRoot();
        var overview = XDocument.Parse(File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "OverviewView.xaml")));
        var actions = overview.Descendants()
            .Where(element => element.Name.LocalName == "Button" && (element.Attribute("Command")?.Value.IndexOf("OpenAttentionCenterCommand", StringComparison.Ordinal) ?? -1) >= 0)
            .ToList();

        Assert.Equal(4, actions.Count);
        Assert.Contains(actions, element => element.Attribute("AutomationProperties.Name")?.Value == "查看需要关注的游戏、原因和建议处理方式");
        Assert.Contains(actions, element => element.Attribute("AutomationProperties.Name")?.Value == "打开维护中心查看完整关注详情");
        Assert.Contains(actions, element => element.Attribute("ToolTip")?.Value == "点击查看需要关注的游戏、原因和建议处理方式");
        Assert.Contains(overview.Descendants(), element => element.Name.LocalName == "ItemsControl" && (element.Attribute("ItemsSource")?.Value.IndexOf("AttentionFindings", StringComparison.Ordinal) ?? -1) >= 0);
    }

    [Fact]
    public void AttentionFindingRowsUseDemoIconTileRhythmWithSuggestedActionText()
    {
        var repositoryRoot = FindRepositoryRoot();
        var overviewPath = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "OverviewView.xaml");
        var overview = XDocument.Parse(File.ReadAllText(overviewPath));
        var itemsControl = overview.Descendants().Single(element => element.Name.LocalName == "ItemsControl" && (element.Attribute("ItemsSource")?.Value.IndexOf("AttentionFindings", StringComparison.Ordinal) ?? -1) >= 0);
        var template = itemsControl.Elements().Single(element => element.Name.LocalName == "ItemsControl.ItemTemplate").Elements().Single();

        // The compact demo home card renders each attention finding as a small icon marker
        // with a game title, a muted reason line and a right-aligned suggested-action text.
        // Keep that structure bound to the real finding DTO instead of adding a per-row button.
        Assert.Equal("DataTemplate", template.Name.LocalName);
        var grid = template.Descendants().Single(element => element.Name.LocalName == "Grid"
            && element.Elements().Any(child => child.Name.LocalName == "Grid.ColumnDefinitions"));
        var columns = grid.Elements().Single(element => element.Name.LocalName == "Grid.ColumnDefinitions").Elements()
            .Select(element => element.Attribute("Width")?.Value).ToArray();
        Assert.Equal(new[] { "26", "*", "220" }, columns);
        var tile = grid.Descendants().Single(element => element.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value == "AttentionFindingIcon");
        Assert.Equal("18", tile.Attribute("Width")?.Value);
        Assert.Equal("18", tile.Attribute("Height")?.Value);
        Assert.Equal("9", tile.Attribute("CornerRadius")?.Value);
        var action = grid.Descendants().Single(element => element.Name.LocalName == "TextBlock"
            && element.Attribute("Text")?.Value == "{Binding SuggestedAction, Mode=OneWay}");
        Assert.Equal("Right", action.Attribute("HorizontalAlignment")?.Value);
        Assert.Equal("Right", action.Attribute("TextAlignment")?.Value);
        Assert.Contains(template.Elements(), element => element.Name.LocalName == "DataTemplate.Triggers");
        var overviewText = File.ReadAllText(overviewPath);
        Assert.Contains("Value=\"Error\"", overviewText);
        Assert.Contains("Value=\"Critical\"", overviewText);
    }

    [Fact]
    public void OverviewMetricSeparatorsOccupyGapsBetweenSixCards()
    {
        var repositoryRoot = FindRepositoryRoot();
        var overview = XDocument.Parse(File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "OverviewView.xaml")));
        var xamlName = XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml");
        var strip = overview.Descendants().Single(element => element.Attribute(xamlName)?.Value == "OverviewStatStrip");
        var layout = strip.Descendants().Single(element => element.Name.LocalName == "Grid"
            && element.Elements().SingleOrDefault(child => child.Name.LocalName == "Grid.ColumnDefinitions")?.Elements().Count() == 11);
        var cardStyles = new[] { "{StaticResource OverviewStatCard}", "{StaticResource OverviewCloudQueueCardButton}" };
        var cards = layout.Descendants().Where(element => cardStyles.Contains(element.Attribute("Style")?.Value))
            .Select(element => element.Attribute("Grid.Column")?.Value)
            .ToArray();
        var separators = layout.Descendants().Where(element => element.Name.LocalName == "Rectangle"
            && element.Attribute("Fill")?.Value == "{DynamicResource GscTableDividerBrush}")
            .Select(element => element.Attribute("Grid.Column")?.Value)
            .ToArray();

        Assert.Equal(new[] { "0", "2", "4", "6", "8", "10" }, cards);
        Assert.Equal(new[] { "1", "3", "5", "7", "9" }, separators);
    }

    [Fact]
    public void SharedDataGridSelectionUsesTrainerRoundedCardChrome()
    {
        var repositoryRoot = FindRepositoryRoot();
        var productionPath = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "WpfUiProduction.xaml");
        var production = XDocument.Parse(File.ReadAllText(productionPath));
        var template = production.Descendants().Single(element => element.Name.LocalName == "ControlTemplate"
            && element.Attribute(XName.Get("Key", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value == "GscRoundedDataGridRowTemplate");
        var selected = template.Descendants().Single(element => element.Name.LocalName == "Trigger"
            && element.Attribute("Property")?.Value == "IsSelected");

        Assert.Contains(selected.Descendants(), element => element.Name.LocalName == "Setter"
            && element.Attribute("TargetName")?.Value == "RowChrome"
            && element.Attribute("Property")?.Value == "CornerRadius"
            && element.Attribute("Value")?.Value == "14");
        Assert.Contains(selected.Descendants(), element => element.Name.LocalName == "Setter"
            && element.Attribute("TargetName")?.Value == "RowChrome"
            && element.Attribute("Property")?.Value == "Margin"
            && element.Descendants().Any(binding => binding.Name.LocalName == "MultiBinding"
                && binding.Attribute("Converter")?.Value == "{StaticResource GscViewportSelectionFrameMarginConverter}"
                && binding.Attribute("ConverterParameter")?.Value == "4,2,0,2"));
        Assert.Contains(selected.Descendants(), element => element.Name.LocalName == "Setter"
            && element.Attribute("TargetName")?.Value == "RowChrome"
            && element.Attribute("Property")?.Value == "Width"
            && (element.Attribute("Value")?.Value ?? "").Contains("ScrollViewer")
            && (element.Attribute("Value")?.Value ?? "").Contains("ViewportWidth")
            && (element.Attribute("Value")?.Value ?? "").Contains("ConverterParameter=8"));
        Assert.Contains(selected.Descendants(), element => element.Name.LocalName == "Setter"
            && element.Attribute("TargetName")?.Value == "RowChrome"
            && element.Attribute("Property")?.Value == "HorizontalAlignment"
            && element.Attribute("Value")?.Value == "Left");
        Assert.Contains(selected.Descendants(), element => element.Name.LocalName == "Setter"
            && element.Attribute("TargetName")?.Value == "RowBackground"
            && element.Attribute("Property")?.Value == "Margin"
            && element.Descendants().Any(binding => binding.Name.LocalName == "MultiBinding"
                && binding.Attribute("Converter")?.Value == "{StaticResource GscViewportSelectionFrameMarginConverter}"
                && binding.Attribute("ConverterParameter")?.Value == "4,2,0,2"));
        Assert.Contains(selected.Descendants(), element => element.Name.LocalName == "Setter"
            && element.Attribute("TargetName")?.Value == "RowBackground"
            && element.Attribute("Property")?.Value == "Width"
            && (element.Attribute("Value")?.Value ?? "").Contains("ConverterParameter=8"));
        Assert.Contains(selected.Descendants(), element => element.Name.LocalName == "Setter"
            && element.Attribute("TargetName")?.Value == "RowContent"
            && element.Attribute("Property")?.Value == "Clip"
            && element.Descendants().Any(binding => binding.Name.LocalName == "Binding"
                && binding.Attribute("Path")?.Value == "ViewportWidth"
                && binding.Attribute("RelativeSource")?.Value?.Contains("ScrollViewer") == true)
            && element.Descendants().Any(binding => binding.Name.LocalName == "Binding"
                && binding.Attribute("Path")?.Value == "HorizontalOffset"
                && binding.Attribute("RelativeSource")?.Value?.Contains("ScrollViewer") == true));
        Assert.Contains(selected.Descendants(), element => element.Name.LocalName == "Setter"
            && element.Attribute("TargetName")?.Value == "RowChrome"
            && element.Attribute("Property")?.Value == "BorderBrush"
            && (element.Attribute("Value")?.Value ?? "").Contains("GscAccentBrush"));
        Assert.Contains(template.Descendants(), element => element.Name.LocalName == "SelectiveScrollingGrid");
        Assert.Contains(template.Descendants(), element => element.Name.LocalName == "DataGridDetailsPresenter");

        var rootGrid = template.Elements().Single(element => element.Name.LocalName == "Grid");
        var rowContent = rootGrid.Elements().Single(element => element.Name.LocalName == "SelectiveScrollingGrid");
        var rowChrome = rootGrid.Elements().Single(element => element.Name.LocalName == "Border"
            && element.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value == "RowChrome");
        Assert.Same(rootGrid, rowContent.Parent);
        Assert.Same(rootGrid, rowChrome.Parent);
        Assert.Equal("False", rowChrome.Attribute("IsHitTestVisible")?.Value);
    }

    [LegacyProductionUiBaselineFact]
    public void OverviewRecentActivityUsesDemoIconTileRhythmWithSemanticTriggers()
    {
        var repositoryRoot = FindRepositoryRoot();
        var overviewPath = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "OverviewView.xaml");
        var overview = XDocument.Parse(File.ReadAllText(overviewPath));
        var overviewText = File.ReadAllText(overviewPath);
        var xamlName = XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml");
        var list = overview.Descendants().Single(element => element.Name.LocalName == "ListBox" && element.Attribute(xamlName)?.Value == "OverviewActivityList");

        // The demo home card renders recent activity as a 38/*/Auto row with a 34x34
        // rounded icon tile, a title, a muted subtitle and the local time on the right.
        // Production keeps the same rhythm while staying bound to real tasks and to the
        // existing SelectedTask cross-page detail linkage.
        Assert.Equal("{Binding OverviewTasks}", list.Attribute("ItemsSource")?.Value);
        Assert.Equal("{Binding SelectedTask}", list.Attribute("SelectedItem")?.Value);
        Assert.Equal("Stretch", list.Attribute("HorizontalContentAlignment")?.Value);
        Assert.Equal("True", list.Attribute("VirtualizingPanel.IsVirtualizing")?.Value);
        Assert.Equal("Recycling", list.Attribute("VirtualizingPanel.VirtualizationMode")?.Value);
        Assert.Equal("True", list.Attribute("ScrollViewer.CanContentScroll")?.Value);
        var template = list.Elements().Single(element => element.Name.LocalName == "ListBox.ItemTemplate").Elements().Single();
        Assert.Equal("DataTemplate", template.Name.LocalName);
        var grid = template.Elements().Single(element => element.Name.LocalName == "Grid");
        var columnWidths = grid.Elements().Single(element => element.Name.LocalName == "Grid.ColumnDefinitions")
            .Elements().Select(element => element.Attribute("Width")?.Value).ToArray();
        Assert.Equal(new[] { "38", "*", "Auto", "74", "96" }, columnWidths);

        var tile = grid.Descendants().Single(element => element.Attribute(xamlName)?.Value == "OverviewTaskStatusPill");
        Assert.Equal("34", tile.Attribute("Width")?.Value);
        Assert.Equal("34", tile.Attribute("Height")?.Value);
        Assert.Equal("10", tile.Attribute("CornerRadius")?.Value);
        Assert.Equal("{DynamicResource GscAccentTintBrush}", tile.Attribute("Background")?.Value);
        var overviewRowStyle = overview.Descendants().Single(element => element.Name.LocalName == "Style"
            && element.Attribute(XName.Get("Key", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value == "OverviewRecentTaskItemStyle");
        var selectedTask = overviewRowStyle.Descendants().Single(element => element.Name.LocalName == "Trigger"
            && element.Attribute("Property")?.Value == "IsSelected");
        Assert.Contains(selectedTask.Descendants(), element => element.Name.LocalName == "Setter"
            && element.Attribute("TargetName")?.Value == "TaskItemChrome"
            && element.Attribute("Property")?.Value == "Margin"
            && element.Attribute("Value")?.Value == "0");
        var itemTemplate = overviewRowStyle.Descendants().Single(element => element.Name.LocalName == "ControlTemplate");
        var itemContent = itemTemplate.Descendants().Single(element => element.Name.LocalName == "ContentPresenter"
            && element.Attribute(xamlName)?.Value == "TaskItemContent");
        Assert.Null(itemContent.Attribute("Width"));
        var overviewTime = grid.Descendants().Single(element => element.Attribute(xamlName)?.Value == "OverviewTaskTimeText");
        Assert.Equal("Right", overviewTime.Attribute("HorizontalAlignment")?.Value);
        Assert.Equal("0,0,4,0", grid.Attribute("Margin")?.Value);
        Assert.Contains("Text=\"&#xE73E;\"", overviewText);

        // Long names and details must trim with a tooltip instead of pushing the row.
        var title = grid.Descendants().Single(element => element.Name.LocalName == "TextBlock" && element.Attribute("Text")?.Value == "{Binding GameName, Mode=OneWay, TargetNullValue=全局}");
        Assert.Equal("CharacterEllipsis", title.Attribute("TextTrimming")?.Value);
        Assert.Equal("{Binding GameName}", title.Attribute("ToolTip")?.Value);
        var taskType = grid.Descendants().Single(element => element.Name.LocalName == "TextBlock" && element.Attribute("Text")?.Value == "{Binding TaskTypeDisplay, Mode=OneWay}");
        Assert.Equal("SemiBold", taskType.Attribute("FontWeight")?.Value);
        var subtitle = grid.Descendants().Single(element => element.Name.LocalName == "TextBlock" && element.Attribute("Text")?.Value == "{Binding DetailMessage, Mode=OneWay}");
        Assert.Equal("11", subtitle.Attribute("FontSize")?.Value);
        Assert.Equal("CharacterEllipsis", subtitle.Attribute("TextTrimming")?.Value);
        Assert.Equal("{Binding DetailMessage}", subtitle.Attribute("ToolTip")?.Value);
        Assert.DoesNotContain("TaskTypeDisplay", subtitle.ToString());
        Assert.DoesNotContain("StateDisplay", subtitle.ToString());
        Assert.Contains("StringFormat={}{0:MM-dd HH:mm}", overviewText);

        // Failed / Running / Cancelled must stay semantically distinct on the tile.
        var triggers = template.Elements().Single(element => element.Name.LocalName == "DataTemplate.Triggers")
            .Elements().Where(element => element.Name.LocalName == "DataTrigger").ToList();
        Assert.Contains(triggers, trigger => trigger.Attribute("Value")?.Value == "Failed"
            && trigger.Descendants().Any(setter => setter.Attribute("TargetName")?.Value == "OverviewTaskStatusPill" && setter.Attribute("Property")?.Value == "Background" && setter.Attribute("Value")?.Value == "{DynamicResource GscErrorTintBrush}"));
        Assert.Contains(triggers, trigger => trigger.Attribute("Value")?.Value == "Running"
            && trigger.Descendants().Any(setter => setter.Attribute("TargetName")?.Value == "OverviewTaskStatusPill" && setter.Attribute("Property")?.Value == "Background" && setter.Attribute("Value")?.Value == "{DynamicResource GscInfoIconFillBrush}"));
        Assert.Contains(triggers, trigger => trigger.Attribute("Value")?.Value == "Cancelled"
            && trigger.Descendants().Any(setter => setter.Attribute("TargetName")?.Value == "OverviewTaskStatusPill" && setter.Attribute("Property")?.Value == "Background" && setter.Attribute("Value")?.Value == "{DynamicResource GscControlFillBrush}"));

        // The shared implicit ListBox contract keeps the capped list virtualized and
        // locally scrollable instead of inheriting a square host panel.
        var production = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "WpfUiProduction.xaml"));
        Assert.Contains("<Style TargetType=\"ListBox\">", production);
        Assert.Contains("VirtualizingPanel.IsVirtualizing\" Value=\"True\"", production);
        Assert.Contains("VirtualizingPanel.VirtualizationMode\" Value=\"Recycling\"", production);
        Assert.Contains("ScrollViewer.VerticalScrollBarVisibility\" Value=\"Auto\"", production);
    }

    [LegacyProductionUiBaselineFact]
    public void OverviewShowsTheSameAttentionAndRuntimeCountersReturnedByTheSnapshot()
    {
        var repositoryRoot = FindRepositoryRoot();
        var overview = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "OverviewView.xaml"));
        var dashboardService = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Worker", "Services", "DashboardService.cs"));

        // The overview must make the two states that are otherwise easy to miss visible:
        // active games and games requiring attention. Keep these bindings OneWay so a
        // read-only snapshot cannot accidentally be written back from a template.
        Assert.Contains("Text=\"{Binding OverviewRunningGamesDisplay, Mode=OneWay}\"", overview);
        Assert.Contains("Text=\"{Binding OverviewWarningGamesDisplay, Mode=OneWay}\"", overview);
        Assert.Contains("snapshot.HealthyGames = snapshot.Games.Count", dashboardService);
        Assert.Contains("snapshot.AttentionGames = snapshot.Games.Count", dashboardService);
        Assert.Contains("snapshot.RiskGames = snapshot.Games.Count", dashboardService);
        Assert.Contains("snapshot.WarningGames = snapshot.AttentionGames + snapshot.RiskGames", dashboardService);
    }

    [LegacyProductionUiBaselineFact]
    public void OverviewStatStripKeepsSixRealSnapshotMetricsWithMotionGatedHover()
    {
        var repositoryRoot = FindRepositoryRoot();
        var overview = XDocument.Parse(File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "OverviewView.xaml")));
        var strip = overview.Descendants().Single(element => element.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value == "OverviewStatStrip");
        var cards = strip.Descendants().Where(element => element.Name.LocalName == "Border" && element.Attribute("Style")?.Value == "{StaticResource OverviewStatCard}").ToList();
        var cloudQueueCard = Assert.Single(strip.Descendants(), element => element.Name.LocalName == "Button"
            && element.Attribute("Style")?.Value == "{StaticResource OverviewCloudQueueCardButton}");

        // The six metrics are real Snapshot counters inside one continuous Demo strip,
        // never demo placeholders.
        Assert.Equal(5, cards.Count);
        Assert.All(cards, card => Assert.Equal("{StaticResource OverviewStatCard}", card.Attribute("Style")?.Value));
        Assert.Equal("{Binding OpenCloudQueueCommand}", cloudQueueCard.Attribute("Command")?.Value);
        Assert.Contains("AutomationProperties.Name=\"打开云端队列\"", cloudQueueCard.ToString());
        Assert.DoesNotContain("查看明细", cloudQueueCard.ToString());
        Assert.Equal("{DynamicResource GscRedesignSectionCard}", strip.Attribute("Style")?.Value);
        Assert.Equal(5, strip.Descendants().Count(element => element.Name.LocalName == "Rectangle" && element.Attribute("Fill")?.Value == "{DynamicResource GscTableDividerBrush}"));
        Assert.Contains("Binding OverviewManagedGamesDisplay, Mode=OneWay", strip.ToString());
        Assert.Contains("Binding OverviewMatchedGamesDisplay, Mode=OneWay", strip.ToString());
        Assert.Contains("Binding OverviewRunningGamesDisplay, Mode=OneWay", strip.ToString());
        Assert.Contains("Binding OverviewWarningGamesDisplay, Mode=OneWay", strip.ToString());
        Assert.Contains("Binding OverviewSnapshotScopeDisplay", strip.ToString());
        Assert.Contains("Binding Snapshot.PendingCloudTasks, Mode=OneWay", strip.ToString());
        Assert.Contains("Binding OverviewUnassignedMediaDisplay, Mode=OneWay", strip.ToString());

        // Hover feedback stays render-only and is wired through EventSetters on the card style.
        var overviewText = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "OverviewView.xaml"));
        Assert.Contains("<EventSetter Event=\"MouseEnter\" Handler=\"OnStatCardMouseEnter\"/>", overviewText);
        Assert.Contains("<EventSetter Event=\"MouseLeave\" Handler=\"OnStatCardMouseLeave\"/>", overviewText);
        Assert.Contains("RenderTransformOrigin", overviewText);

        // The dashboard motion gate must reach the overview cards. The shared service
        // disables animation for the user setting, High Contrast and system preferences.
        var dashboardCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml.cs"));
        Assert.Contains("OverviewWorkspaceView.UiAnimationsEnabled = MotionEnabled;", dashboardCode);
        var overviewCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "OverviewView.xaml.cs"));
        Assert.Contains("GscMotion.IsEnabled(UiAnimationsEnabled)", overviewCode);
        Assert.Contains("AnimateTranslate(sender as FrameworkElement, 0, -3, GscMotion.MotionDurationKind.Normal)", overviewCode);
    }

    [Fact]
    public void OverviewActivityRowsAndCloudQueueCardKeepVisualContentAndOneClickNavigation()
    {
        var repositoryRoot = FindRepositoryRoot();
        var overview = XDocument.Parse(File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "OverviewView.xaml")));
        var xamlKey = XName.Get("Key", "http://schemas.microsoft.com/winfx/2006/xaml");
        var xamlName = XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml");
        var timeline = overview.Descendants().Single(element => element.Attribute(xamlName)?.Value == "OverviewActivityTimelineList");
        var activityButton = timeline.Descendants().Single(element => element.Name.LocalName == "Button");
        var activityStyle = overview.Descendants().Single(element => element.Name.LocalName == "Style"
            && element.Attribute(xamlKey)?.Value == "OverviewActivityRowButton");
        var cloudQueueCard = overview.Descendants().Single(element => element.Name.LocalName == "Button"
            && element.Attribute("Style")?.Value == "{StaticResource OverviewCloudQueueCardButton}");
        var cloudQueueStyle = overview.Descendants().Single(element => element.Name.LocalName == "Style"
            && element.Attribute(xamlKey)?.Value == "OverviewCloudQueueCardButton");

        Assert.Equal("{StaticResource OverviewActivityRowButton}", activityButton.Attribute("Style")?.Value);
        Assert.Contains(activityStyle.Elements().Where(element => element.Name.LocalName == "Setter"), setter =>
            setter.Attribute("Property")?.Value == "ContentTemplate" && setter.Attribute("Value")?.Value == "{x:Null}");
        Assert.Equal("{Binding OpenCloudQueueCommand}", cloudQueueCard.Attribute("Command")?.Value);
        Assert.Contains("AutomationProperties.Name=\"打开云端队列\"", cloudQueueCard.ToString());
        Assert.DoesNotContain("查看明细", cloudQueueCard.ToString());
        Assert.Contains(cloudQueueStyle.Elements().Where(element => element.Name.LocalName == "Setter"), setter =>
            setter.Attribute("Property")?.Value == "ContentTemplate" && setter.Attribute("Value")?.Value == "{x:Null}");
    }

    [LegacyProductionUiBaselineFact]
    public void OverviewHeroMatchesDemoHeadlineScaleWithWideAmbientMaterial()
    {
        var repositoryRoot = FindRepositoryRoot();
        var overviewPath = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "OverviewView.xaml");
        var overview = XDocument.Parse(File.ReadAllText(overviewPath));
        var overviewText = File.ReadAllText(overviewPath);

        // Demo HomeView's TODAY headline is 35px; production keeps the same scale while
        // preserving the semantic DataTriggers on the same TextBlock (no demo placeholders).
        Assert.Contains("FontSize=\"35\"", overviewText);
        Assert.Contains("存在需要处理的项目", overviewText);
        Assert.Contains("整体状态安全", overviewText);
        Assert.Contains("Worker 异常", overviewText);

        // The hero uses the shared full-surface material veil instead of separate circular
        // color spots, and the veil must remain behind the real headline and status pills.
        Assert.Contains("GscAmbientWideWashBrush", overviewText);
        Assert.DoesNotContain("RadialGradientBrush", overviewText);
        Assert.DoesNotContain("BlurEffect", overviewText);

    }

    [Fact]
    public void OverviewPrioritizesPendingAndRecentTasksBeforeSecondaryContent()
    {
        var repositoryRoot = FindRepositoryRoot();
        var overview = XDocument.Parse(File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "OverviewView.xaml")));
        var xamlName = XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml");
        var heroGameRow = overview.Descendants().Single(element => element.Attribute(xamlName)?.Value == "OverviewHeroAndGameRow");
        var hero = overview.Descendants().Single(element => element.Attribute(xamlName)?.Value == "OverviewTodayHeroCard");
        var currentGame = overview.Descendants().Single(element => element.Attribute(xamlName)?.Value == "OverviewCurrentGameCard");
        var metrics = overview.Descendants().Single(element => element.Attribute(xamlName)?.Value == "OverviewStatStrip");
        var heroPills = overview.Descendants().Single(element => element.Attribute(xamlName)?.Value == "OverviewHeroStatusPills");
        var recentAccess = overview.Descendants().Single(element => element.Attribute(xamlName)?.Value == "OverviewRecentAccessCard");
        var globalActivity = overview.Descendants().Single(element => element.Attribute(xamlName)?.Value == "OverviewGlobalActivityCard");
        var activity = overview.Descendants().Single(element => element.Attribute(xamlName)?.Value == "OverviewActivityList");
        var activityColumn = overview.Descendants().Single(element => element.Attribute(xamlName)?.Value == "OverviewActivityColumn");
        var recentTasksCard = overview.Descendants().Single(element => element.Attribute(xamlName)?.Value == "OverviewRecentActivityCard");
        var risk = overview.Descendants().Single(element => element.Attribute(xamlName)?.Value == "OverviewRiskCard");
        var findings = overview.Descendants().Single(element => element.Attribute(xamlName)?.Value == "OverviewFindingsCard");
        var toolbar = overview.Descendants().Single(element => element.Attribute(xamlName)?.Value == "OverviewHomeToolbar");

        // Home starts with its real global operations and one concise priority action,
        // followed by recent tasks and the pending/risk rail. Repeated counters and
        // unrelated recent/global-history panels stay out of the rendered home flow.
        Assert.Equal("0", toolbar.Attribute("Grid.Row")?.Value);
        Assert.Equal("1", heroGameRow.Attribute("Grid.Row")?.Value);
        Assert.Same(heroGameRow, hero.Parent);
        Assert.Same(heroGameRow, currentGame.Parent);
        Assert.Equal("0", hero.Attributes().Single(attribute => attribute.Name.LocalName == "Grid.Row").Value);
        Assert.Equal("0", currentGame.Attributes().Single(attribute => attribute.Name.LocalName == "Grid.Row").Value);
        Assert.Equal("3", activityColumn.Attribute("Grid.Row")?.Value);
        Assert.Equal("1", recentTasksCard.Attribute("Grid.Row")?.Value);
        Assert.Equal("0", risk.Attribute("Grid.Row")?.Value);
        Assert.Equal("1", findings.Attribute("Grid.Row")?.Value);
        Assert.Equal("{Binding OverviewTasks}", activity.Attribute("ItemsSource")?.Value);
        Assert.Equal("{Binding SelectedTask}", activity.Attribute("SelectedItem")?.Value);
        Assert.Contains("Command=\"{Binding OverviewPriorityActionCommand}\"", hero.ToString());
        Assert.Contains("Command=\"{Binding RefreshCommand}\"", toolbar.ToString());
        Assert.Contains("Command=\"{Binding BackupAllCommand}\"", toolbar.ToString());
        Assert.Contains("Command=\"{Binding SyncMediaCommand}\"", toolbar.ToString());
        Assert.Equal("Collapsed", currentGame.Attribute("Visibility")?.Value);
        Assert.Equal("Collapsed", metrics.Attribute("Visibility")?.Value);
        Assert.Equal("Collapsed", heroPills.Attribute("Visibility")?.Value);
        Assert.Equal("Collapsed", recentAccess.Attribute("Visibility")?.Value);
        Assert.Equal("Collapsed", globalActivity.Attribute("Visibility")?.Value);

        var overviewCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "OverviewView.xaml.cs"));
        Assert.Contains("Grid.SetColumnSpan(OverviewTodayHeroCard, 3);", overviewCode);
        Assert.Contains("OverviewStackScrollSurface.VerticalScrollBarVisibility = ScrollBarVisibility.Auto", overviewCode);
        Assert.DoesNotContain("stackHeroAndGame", overviewCode);
    }

    [LegacyProductionUiBaselineFact]
    public void OverviewStatCardsShowRealRatioBarsThatCollapseOnEmptyLibrary()
    {
        var repositoryRoot = FindRepositoryRoot();
        var overview = XDocument.Parse(File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "OverviewView.xaml")));
        var strip = overview.Descendants().Single(element => element.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value == "OverviewStatStrip");
        var bars = strip.Descendants().Where(element => element.Name.LocalName == "ProgressBar").ToList();

        // Lightweight real-data charts: the coverage and attention ratio bars reuse the
        // shared ProgressBar template and bind only real Snapshot counters, OneWay.
        Assert.Equal(2, bars.Count);
        var matchedBar = Assert.Single(bars, bar => bar.Attribute("Value")?.Value == "{Binding Snapshot.MatchedGames, Mode=OneWay}");
        Assert.Equal("{Binding Snapshot.ManagedGames, Mode=OneWay}", matchedBar.Attribute("Maximum")?.Value);
        var warningBar = Assert.Single(bars, bar => bar.Attribute("Value")?.Value == "{Binding Snapshot.WarningGames, Mode=OneWay}");
        Assert.Equal("{Binding Snapshot.ManagedGames, Mode=OneWay}", warningBar.Attribute("Maximum")?.Value);
        Assert.Equal("{DynamicResource GscWarningBrush}", warningBar.Attribute("Foreground")?.Value);

        // Zero-denominator guard: both bars collapse when the library is empty so the
        // host ProgressBar never sizes PART_Indicator against Maximum == 0.
        var collapseTriggers = strip.Descendants()
            .Where(element => element.Name.LocalName == "DataTrigger"
                && element.Attribute("Binding")?.Value == "{Binding Snapshot.ManagedGames}"
                && element.Attribute("Value")?.Value == "0")
            .ToList();
        Assert.Equal(2, collapseTriggers.Count);
        Assert.All(collapseTriggers, trigger =>
            Assert.Contains("Setter Property=\"Visibility\" Value=\"Collapsed\"", trigger.ToString()));
    }

    [Fact]
    public void SharedPageScrollViewerStretchesContentAndLeavesBottomBreathingRoom()
    {
        var repositoryRoot = FindRepositoryRoot();
        var designTokens = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "DesignTokens.xaml"));

        Assert.Contains("x:Key=\"GscPageScrollViewer\"", designTokens);
        Assert.Contains("<Setter Property=\"VerticalScrollBarVisibility\" Value=\"Auto\"/>", designTokens);
        Assert.Contains("<Setter Property=\"HorizontalContentAlignment\" Value=\"Stretch\"/>", designTokens);
        Assert.Contains("<Setter Property=\"VerticalContentAlignment\" Value=\"Top\"/>", designTokens);
        Assert.Contains("<Setter Property=\"Padding\" Value=\"0,0,4,6\"/>", designTokens);
    }

    [Fact]
    public void SaveHistoryUsesReadableStatusLabelsAndRoundedStatusTemplates()
    {
        var repositoryRoot = FindRepositoryRoot();
        var savePath = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "SaveCenterView.xaml");
        var save = XDocument.Parse(File.ReadAllText(savePath));
        var history = save.Descendants().Single(element => element.Name.LocalName == "TabItem" && element.Attribute("Header")?.Value == "历史版本");

        Assert.Contains(history.Descendants(), element => element.Name.LocalName == "DataGridTemplateColumn" && element.Attribute("Header")?.Value == "类型");
        Assert.Contains(history.Descendants(), element => element.Name.LocalName == "DataGridTemplateColumn" && element.Attribute("Header")?.Value == "状态");
        var dashboardDtos = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Contracts", "DashboardDtos.cs"));
        Assert.Contains("BackupTypeDisplay", dashboardDtos);
        Assert.Contains("LockStateDisplay", dashboardDtos);
        Assert.Contains(history.Descendants(), element => element.Name.LocalName == "Border" && (element.Attribute("Style")?.Value.IndexOf("GscRedesignTableStatusPill", StringComparison.Ordinal) ?? -1) >= 0);
    }

    [Fact]
    public void TrainerCardsUseReadableAutoStartStatusInsteadOfRawBoolean()
    {
        var repositoryRoot = FindRepositoryRoot();
        var trainer = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "TrainerCenterView.xaml"));
        var contract = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Contracts", "TrainerDtos.cs"));

        Assert.Contains("Text=\"{Binding AutoStartDisplay, Mode=OneWay}\"", trainer);
        Assert.DoesNotContain("Text=\"{Binding AutoStart, Mode=OneWay}\"", trainer);
        Assert.Contains("public string AutoStartDisplay => AutoStart", contract);
    }

    [Fact]
    public void CustomToolSettingsExposeConservativeProcessAndRiskPolicies()
    {
        var repositoryRoot = FindRepositoryRoot();
        var trainer = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "TrainerCenterView.xaml"));
        var contract = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Contracts", "TrainerDtos.cs"));
        var viewModel = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "ViewModels", "DashboardViewModel.cs"));

        Assert.Contains("GameToolIfAlreadyRunningOptions", trainer);
        Assert.Contains("GameToolRiskCategoryOptions", trainer);
        Assert.Contains("SelectedGameTool.IfAlreadyRunning", trainer);
        Assert.Contains("SelectedGameTool.RiskCategory", trainer);
        Assert.Contains("SelectedGameTool.AllowUnknownToolWithAntiCheat", trainer);
        Assert.Contains("反作弊游戏中允许此未分类工具自动启动", trainer);
        Assert.Contains("未分类（反作弊游戏需授权）", viewModel);
        Assert.DoesNotContain("自动启动将暂缓", viewModel);
        Assert.Contains("GAME_TOOL_PROCESS_UNREADABLE", File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Worker", "Services", "GameToolService.cs")));
        Assert.Contains("GameToolIfAlreadyRunning IfAlreadyRunning", contract);
        Assert.Contains("GameToolRiskCategory RiskCategory", contract);
        Assert.Contains("AllowUnknownToolWithAntiCheat", contract);
    }

    [Fact]
    public void ProtectionPromptUsesThreeExplicitChoices()
    {
        var repositoryRoot = FindRepositoryRoot();
        var view = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml"));
        var code = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml.cs"));

        Assert.Contains("DialogNeverButton", view);
        Assert.Contains("DialogLaterButton", view);
        Assert.Contains("OnDialogNeverClick", code);
        Assert.Contains("OnDialogLaterClick", code);
        Assert.Contains("EnableRecommended", code);
    }

    [LegacyProductionUiBaselineFact]
    public void RecentProtectionCardSupportsSelectionAndRecommendedBatchAction()
    {
        var repositoryRoot = FindRepositoryRoot();
        var view = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "OverviewView.xaml"));
        var contract = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Core", "Services", "RecentProtectionAssessmentService.cs"));
        var viewModel = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "ViewModels", "DashboardViewModel.cs"));

        Assert.Contains("ApplyRecommendedProtectionCommand", view);
        Assert.Contains("IsSelected, Mode=TwoWay", view);
        Assert.Contains("StatusDisplay", view);
        Assert.Contains("public bool IsSelected", contract);
        Assert.Contains("public string StatusDisplay", contract);
        Assert.Contains("ProtectionRecommendationPreview.Build", viewModel);
        Assert.Contains("ConfirmAsync", viewModel);
        Assert.Contains("确认应用", viewModel);
    }

    [Fact]
    public void TaskAndMaintenanceTablesUseReadableSemanticStatusTemplates()
    {
        var repositoryRoot = FindRepositoryRoot();
        var task = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "TaskCenterView.xaml"));
        var overview = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "OverviewView.xaml"));
        var maintenance = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MaintenanceView.xaml"));
        var contracts = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Contracts", "OperationDtos.cs"));

        Assert.Contains("x:Name=\"TaskStatusPill\"", task);
        Assert.Contains("x:Name=\"OverviewTaskStatusPill\"", overview);
        Assert.Contains("x:Name=\"SeverityPill\"", maintenance);
        Assert.DoesNotContain("Header=\"等级\" Binding=\"{Binding Severity}\"", maintenance);
        Assert.Contains("Text=\"{Binding SeverityDisplay, Mode=OneWay}\"", maintenance);
        Assert.Contains("public string SeverityDisplay => Severity switch", contracts);
    }

    [Fact]
    public void OptionalWpfUiProbeKeepsItsChecklistInsideAFixedGridRow()
    {
        var repositoryRoot = FindRepositoryRoot();
        var probe = XDocument.Parse(File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "Development", "UiFrameworkProbeView.xaml")));
        var checklist = probe.Descendants().Single(element => element.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value == "ProbeChecklist");

        Assert.Equal("ListBox", checklist.Name.LocalName);
        Assert.Equal("1", checklist.Attribute("Grid.Row")?.Value);
        Assert.DoesNotContain(checklist.Ancestors(), ancestor => ancestor.Name.LocalName == "StackPanel");
        Assert.Contains(checklist.Ancestors(), ancestor => ancestor.Name.LocalName == "Grid");
        Assert.Equal("132", checklist.Parent?.Elements().First(element => element.Name.LocalName == "Grid.RowDefinitions").Elements().ElementAt(1).Attribute("Height")?.Value);
    }

    [Fact]
    public void MediaSourcesKeepPathEditingAndSafetyCommandsReachableInCompactLayouts()
    {
        var repositoryRoot = FindRepositoryRoot();
        var media = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MediaCenterView.xaml"));
        var codeBehind = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MediaCenterView.xaml.cs"));

        Assert.Contains("x:Name=\"MediaSourceFields\"", media);
        Assert.Contains("x:Name=\"MediaSourceLayout\"", media);
        Assert.Contains("x:Name=\"MediaSourceFormScroller\"", media);
        Assert.Contains("Command=\"{Binding AddMediaSourceCommand}\"", media);
        Assert.Contains("Command=\"{Binding DataContext.UpdateMediaSourceCommand", media);
        Assert.Contains("Command=\"{Binding DataContext.DeleteMediaSourceCommand", media);
        Assert.Contains("Property=\"EnableRowVirtualization\" Value=\"True\"", media);
        Assert.Contains("var sourceStack = width < 900", codeBehind);
        Assert.Contains("MediaSourceFields.Columns = sourceStack ? 1 : 2", codeBehind);
        Assert.Contains("Grid.SetColumnSpan(MediaSourceRulesFrame, sourceStack ? 3 : 1)", codeBehind);
    }

    [Fact]
    public void DeviceDecisionsPreserveProtectedRecoveryAndReadableCompactFields()
    {
        var repositoryRoot = FindRepositoryRoot();
        var maintenance = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MaintenanceView.xaml"));

        Assert.Contains("x:Name=\"MaintenanceDeviceInspectorScrollViewer\"", maintenance);
        Assert.Contains("Command=\"{Binding SaveDeviceDecisionCommand}\"", maintenance);
        Assert.Contains("Command=\"{Binding StageRemoteBackupCommand}\"", maintenance);
        Assert.Contains("Command=\"{Binding RestoreStagedRemoteBackupCommand}\"", maintenance);
        Assert.Contains("仅记录判断依据", maintenance);
    }

    [Fact]
    public void DenseGridLongTextUsesTheSharedEllipsisAndTooltipStyle()
    {
        var repositoryRoot = FindRepositoryRoot();
        var dashboard = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml"));
        var workspacePaths = new[] { "OverviewView.xaml", "SaveCenterView.xaml", "TrainerCenterView.xaml", "MediaCenterView.xaml", "TaskCenterView.xaml", "MaintenanceView.xaml" }
            .Select(name => Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", name))
            .ToArray();
        var workspaceText = string.Join("\n", workspacePaths.Select(File.ReadAllText));

        Assert.Contains("x:Key=\"GscLongTextCell\"", dashboard);
        Assert.Contains("BasedOn=\"{StaticResource GscLeftCellText}\"", dashboard);
        Assert.Contains("ToolTip\" Value=\"{Binding Text, RelativeSource={RelativeSource Self}}\"", dashboard);

        var documents = workspacePaths.Select(path => XDocument.Parse(File.ReadAllText(path))).ToArray();
        var columns = documents.SelectMany(document => document.Descendants().Where(element => element.Name.LocalName == "DataGridTextColumn"));
        foreach (var column in new[]
        {
            new { Header = "目标游戏", Binding = "GameName" },
            new { Header = "其他设备", Binding = "RemoteDevice" },
            new { Header = "人工决策", Binding = "DecisionDisplay" },
            new { Header = "标题", Binding = "Title" }
        })
        {
            var columnElement = columns.FirstOrDefault(element =>
                element.Name.LocalName == "DataGridTextColumn"
                && element.Attribute("Header")?.Value == column.Header
                    && (element.Attribute("Binding")?.Value.IndexOf(column.Binding, StringComparison.Ordinal) ?? -1) >= 0);
            Assert.NotNull(columnElement);
            Assert.True(
                (columnElement!.Attribute("ElementStyle")?.Value.IndexOf("LongText", StringComparison.Ordinal) ?? -1) >= 0
                || columnElement.Descendants().Any(element =>
                    element.Name.LocalName == "Style"
                    && (element.Attribute("BasedOn")?.Value.IndexOf("LongText", StringComparison.Ordinal) ?? -1) >= 0),
                $"长文本表格列未复用共享 LongTextCell：Header={column.Header}, Binding={column.Binding}");
        }

        Assert.Contains("VirtualizingPanel.VirtualizationMode=\"Recycling\"", workspaceText);
        Assert.All(documents.SelectMany(document => document.Descendants().Where(element => element.Name.LocalName == "DataGrid")),
            grid => Assert.DoesNotContain(grid.Descendants(), element => element.Name.LocalName == "BlurEffect"));
    }

    [Fact]
    public void FiniteWidthComboBoxesUseTheSharedLongTextTemplate()
    {
        var repositoryRoot = FindRepositoryRoot();
        var dashboard = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml"));
        var workspacePaths = new[] { "SaveCenterView.xaml", "TrainerCenterView.xaml", "MediaCenterView.xaml", "MaintenanceView.xaml" }
            .Select(name => Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", name))
            .ToArray();
        var combined = dashboard + "\n" + string.Join("\n", workspacePaths.Select(File.ReadAllText));

        Assert.Contains("x:Key=\"GscComboBoxLongText\"", combined);
        Assert.Contains("<Setter Property=\"Foreground\" Value=\"{DynamicResource GscPrimaryTextBrush}\"/>", combined);
        Assert.Contains("<Setter Property=\"TextElement.Foreground\" Value=\"{DynamicResource GscPrimaryTextBrush}\"/>", combined);
        Assert.Contains("<Setter Property=\"TextTrimming\" Value=\"CharacterEllipsis\"/>", combined);
        Assert.Contains("<Setter Property=\"ToolTip\" Value=\"{Binding Text, RelativeSource={RelativeSource Self}}\"/>", combined);
        Assert.Contains("x:Key=\"MediaGameTargetTemplate\"", combined);
        Assert.Contains("Text=\"{Binding IdentityDisplay}\" Style=\"{DynamicResource GscCaptionStyle}\" TextTrimming=\"CharacterEllipsis\"", combined);

        var documents = new[] { XDocument.Parse(dashboard) }.Concat(workspacePaths.Select(path => XDocument.Parse(File.ReadAllText(path)))).ToArray();
        var xamlName = XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml");
        var comboBoxes = documents.SelectMany(document => document.Descendants().Where(element => element.Name.LocalName == "ComboBox")).ToList();
        var targets = new[]
        {
            new { Description = "ImportEntryCandidates", Match = (Func<XElement, bool>)(element => element.Attribute("ItemsSource")?.Value == "{Binding ImportEntryCandidates}") },
            new { Description = "SelectedGameTool.Versions", Match = (Func<XElement, bool>)(element => element.Attribute("ItemsSource")?.Value == "{Binding SelectedGameTool.Versions}") },
            new { Description = "MediaTargetGame", Match = (Func<XElement, bool>)(element => element.Attribute("SelectedItem")?.Value == "{Binding MediaTargetGame}") },
            new { Description = "ProcessMappingTargetGame", Match = (Func<XElement, bool>)(element => element.Attribute("SelectedItem")?.Value == "{Binding ProcessMappingTargetGame}") },
            new { Description = "CloudTransferStateOptions", Match = (Func<XElement, bool>)(element => element.Attribute("ItemsSource")?.Value == "{Binding CloudTransferStateOptions}") },
            new { Description = "CloudTransferKindOptions", Match = (Func<XElement, bool>)(element => element.Attribute("ItemsSource")?.Value == "{Binding CloudTransferKindOptions}") }
        };

        foreach (var target in targets)
        {
            var matches = comboBoxes.Where(target.Match).ToList();
            Assert.NotEmpty(matches);
            foreach (var comboBox in matches)
            {
                var usesMediaGameTargetTemplate = (comboBox.Attribute("ItemTemplate")?.Value ?? string.Empty)
                    .IndexOf("MediaGameTargetTemplate", StringComparison.Ordinal) >= 0;
                Assert.True(
                    comboBox.Descendants().Any(element =>
                        element.Name.LocalName == "TextBlock"
                        && ((element.Attribute("Style")?.Value.IndexOf("GscComboBoxLongText", StringComparison.Ordinal) ?? -1) >= 0
                            || element.Attribute("TextTrimming")?.Value == "CharacterEllipsis"))
                    || usesMediaGameTargetTemplate,
                    "受限宽度下拉选择未复用 GscComboBoxLongText：" + target.Description);
            }
        }

        Assert.DoesNotContain("DisplayMemberPath=\"Display\"", combined);
        Assert.DoesNotContain("DisplayMemberPath=\"VersionName\"", combined);
    }

    [Fact]
    public void LargeGameLibrariesUseOneVirtualizedSearchableSelectorSurface()
    {
        var repositoryRoot = FindRepositoryRoot();
        var dashboard = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml"));
        var dashboardCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml.cs"));
        var dashboardViewModel = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "ViewModels", "DashboardViewModel.cs"));
        var xaml = XDocument.Parse(dashboard);
        var xamlName = XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml");

        var contextButton = xaml.Descendants().SingleOrDefault(element =>
            element.Name.LocalName == "Button"
            && element.Attribute(xamlName)?.Value == "CompactGameSelector");
        Assert.NotNull(contextButton);
        Assert.Null(contextButton!.Attribute("ItemsSource"));
        Assert.Contains("OnToggleGameBrowserClick", contextButton.Attribute("Click")?.Value ?? string.Empty);
        Assert.Contains("SelectedGame.Name", contextButton.ToString(SaveOptions.DisableFormatting));

        var gameList = xaml.Descendants().SingleOrDefault(element =>
            element.Name.LocalName == "ListBox"
            && element.Attribute("ItemsSource")?.Value == "{Binding GamePicker.ItemsView}");
        Assert.NotNull(gameList);
        Assert.Equal(1, xaml.Descendants().Count(element =>
            element.Name.LocalName == "ListBox"
            && element.Attribute("ItemsSource")?.Value == "{Binding GamePicker.ItemsView}"));
        Assert.Equal("True", gameList!.Attribute("VirtualizingPanel.IsVirtualizing")?.Value);
        Assert.Equal("Recycling", gameList.Attribute("VirtualizingPanel.VirtualizationMode")?.Value);
        Assert.Equal("True", gameList.Attribute("ScrollViewer.CanContentScroll")?.Value);
        Assert.Equal("OnGameSelectionChanged", gameList.Attribute("SelectionChanged")?.Value);
        Assert.Equal("OnGamePickerMouseUp", gameList.Attribute("PreviewMouseLeftButtonUp")?.Value);
        Assert.Equal("OnGamePickerPreviewKeyDown", gameList.Attribute("PreviewKeyDown")?.Value);
        var gameSearch = xaml.Descendants().Single(element => element.Name.LocalName == "TextBox" && element.Attribute(xamlName)?.Value == "GameSearchTextBox");
        Assert.Equal("OnGamePickerPreviewKeyDown", gameSearch.Attribute("PreviewKeyDown")?.Value);
        Assert.Equal("30,7,38,7", gameSearch.Attribute("Padding")?.Value);
        var gameSearchHint = xaml.Descendants().Single(element => element.Name.LocalName == "TextBlock"
            && element.Attribute("Text")?.Value == "搜索游戏…");
        Assert.Equal("30,0,38,0", gameSearchHint.Attribute("Margin")?.Value);

        Assert.Contains("GamePicker.SearchText", dashboard);
        Assert.Contains("GamePicker.StatusFilterOptions", dashboard);
        Assert.Contains("GamePicker.SortOptions", dashboard);
        Assert.Contains("GamePicker.PlatformFilterOptions", dashboard);
        Assert.Contains("GamePicker.PlatformFilter, Mode=OneWay", dashboard);
        Assert.Contains("DropDownClosed=\"OnGamePickerFilterDropDownClosed\"", dashboard);
        Assert.Contains("TargetNullValue=全部, FallbackValue=全部", dashboard);
        Assert.Contains("GameSwitcherHost.Visibility = gameScopedWorkspace", dashboardCode);
        Assert.Contains("ToggleGameBrowserButton.Visibility = Visibility.Collapsed", dashboardCode);
        Assert.Contains("LoadSelectionDetailsAsync", dashboardViewModel);
        Assert.Contains("CancelDetailsLoad();", dashboardViewModel);
        Assert.Contains("expectedGeneration", dashboardViewModel);
        Assert.Contains("OnGamePickerPreviewKeyDown", dashboardCode);
        Assert.DoesNotContain("x:Name=\"OverviewGameSelector\"", dashboard);
        Assert.Equal(1, xaml.Descendants().Count(element => element.Name.LocalName == "Button" && element.Attribute(xamlName)?.Value == "CompactGameSelector"));
        Assert.Contains("gameScopedWorkspace = viewModel.CurrentWorkspace != WorkspaceKind.Tasks", dashboardCode);

        foreach (var workspace in new[] { "OverviewView.xaml", "SaveCenterView.xaml", "TrainerCenterView.xaml", "MediaCenterView.xaml", "TaskCenterView.xaml", "MaintenanceView.xaml" })
        {
            var workspaceText = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", workspace));
            Assert.DoesNotContain("GamePicker.ItemsView", workspaceText);
            Assert.DoesNotContain("CompactGameSelector", workspaceText);
        }
    }

    [LegacyProductionUiBaselineFact]
    public void OverviewWorkspaceIsPhysicallyExtractedWithoutBreakingResponsiveCoordinator()
    {
        var repositoryRoot = FindRepositoryRoot();
        var dashboard = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml"));
        var dashboardCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml.cs"));
        var overviewPath = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "OverviewView.xaml");
        var overview = XDocument.Parse(File.ReadAllText(overviewPath));

        Assert.Contains("x:Name=\"OverviewWorkspaceTab\"", dashboard);
        Assert.Contains("<views:OverviewView x:Name=\"OverviewWorkspaceView\"/>", dashboard);
        Assert.DoesNotContain("SetVisibility(OverviewTab, false);", dashboardCode);
        Assert.DoesNotContain("OverviewTab", dashboard);
        Assert.Contains("OverviewWorkspaceView.ApplyResponsiveColumns(stackOverview);", dashboardCode);
        Assert.Contains("OverviewWorkspaceView.ApplyResponsiveHeight(height, stackOverview);", dashboardCode);
        Assert.Contains("OverviewWorkspaceView.OverviewCompactSecondaryRowHeight", dashboardCode);

        var overviewGrid = overview.Descendants().Single(element => element.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value == "OverviewLayoutGrid");
        Assert.Contains(overviewGrid.Descendants(), element => element.Name.LocalName == "Grid");
        var metricPanel = overview.Descendants().Single(element => element.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value == "OverviewMetricPanel");
        Assert.Equal("WrapPanel", metricPanel.Name.LocalName);
        Assert.DoesNotContain("OverviewMetricPanel.Columns", File.ReadAllText(overviewPath + ".cs"));
        var activityList = overview.Descendants().Single(element => element.Name.LocalName == "ListBox" && element.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value == "OverviewActivityList");
        Assert.Equal("{Binding OverviewTasks}", activityList.Attribute("ItemsSource")?.Value);
        Assert.Equal("{Binding SelectedTask}", activityList.Attribute("SelectedItem")?.Value);
        Assert.DoesNotContain(activityList.Ancestors(), ancestor => ancestor.Name.LocalName == "StackPanel");
        var productionTheme = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "WpfUiProduction.xaml"));
        Assert.Contains("<Style TargetType=\"ListBox\">", productionTheme);
        Assert.Contains("VirtualizingPanel.IsVirtualizing\" Value=\"True\"", productionTheme);
        Assert.Contains("VirtualizingPanel.VirtualizationMode\" Value=\"Recycling\"", productionTheme);
        Assert.Contains("OpenAttentionFindingCommand", File.ReadAllText(overviewPath));
        Assert.Contains("x:Name=\"OverviewRiskScrollViewer\"", File.ReadAllText(overviewPath));
        Assert.Contains("x:Name=\"OverviewSecondaryScrollViewer\"", File.ReadAllText(overviewPath));
        Assert.DoesNotContain("OverviewSecondaryScrollViewer.MaxHeight", File.ReadAllText(overviewPath + ".cs"));
        Assert.DoesNotContain("OverviewSecondaryScrollViewer.VerticalScrollBarVisibility", File.ReadAllText(overviewPath + ".cs"));
        Assert.DoesNotContain("OverviewHomeToolbarActions", File.ReadAllText(overviewPath + ".cs"));
        Assert.DoesNotContain("OverviewRiskScrollViewer.MaxHeight", File.ReadAllText(overviewPath + ".cs"));
        Assert.DoesNotContain("OverviewRiskScrollViewer.VerticalScrollBarVisibility", File.ReadAllText(overviewPath + ".cs"));
        Assert.Contains("RowDefinition x:Name=\"OverviewSummaryRow\" Height=\"Auto\"", File.ReadAllText(overviewPath));
        Assert.Contains("GscRedesignSectionCard}\" VerticalAlignment=\"Top\">", File.ReadAllText(overviewPath));
        Assert.Contains("VerticalAlignment=\"Top\">", File.ReadAllText(overviewPath));
    }

    [Fact]
    public void DashboardDoesNotRenderASecondLegacyOverviewMetricStrip()
    {
        var repositoryRoot = FindRepositoryRoot();
        var dashboard = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml"));
        var dashboardCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml.cs"));

        // OverviewView owns the summary surface. Keeping the old six-card strip in the
        // Dashboard shell duplicates information and consumes the vertical budget needed by
        // the real activity/risk workspace at ordinary window sizes.
        Assert.DoesNotContain("x:Name=\"MetricsPanel\"", dashboard);
        Assert.DoesNotContain("MetricsPanel", dashboardCode);
        Assert.Contains("<views:OverviewView x:Name=\"OverviewWorkspaceView\"/>", dashboard);
    }

    [Fact]
    public void DashboardWorkspacePresentationKeepsHeaderContextInSync()
    {
        var repositoryRoot = FindRepositoryRoot();
        var dashboardCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml.cs"));

        // Workspace tabs can be selected by attention-center navigation, restored state,
        // or an isolated render harness without raising the sidebar RadioButton event.
        // The Demo's page title must follow the visible workspace in all of those paths.
        Assert.Contains("private void UpdateWorkspaceHeader(WorkspaceKind workspace)", dashboardCode);
        Assert.Equal(2, Regex.Matches(dashboardCode, "UpdateWorkspaceHeader\\(workspace\\);").Count);
        Assert.Contains("PageTitleText.Text = \"媒体中心\"", dashboardCode);
        Assert.Contains("PageTitleText.Text = \"维护中心\"", dashboardCode);
        Assert.Contains("PageTitleText.Text = \"任务中心\"", dashboardCode);
    }

    [Fact]
    public void TaskWorkspaceIsPhysicallyExtractedAsAGlobalVirtualizedSurface()
    {
        var repositoryRoot = FindRepositoryRoot();
        var dashboard = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml"));
        var dashboardCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml.cs"));
        var taskPath = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "TaskCenterView.xaml");
        var task = XDocument.Parse(File.ReadAllText(taskPath));

        Assert.Contains("x:Name=\"TaskWorkspaceTab\"", dashboard);
        Assert.Contains("<views:TaskCenterView x:Name=\"TaskWorkspaceView\"/>", dashboard);
        Assert.DoesNotContain("SetVisibility(TaskTab, false);", dashboardCode);
        Assert.DoesNotContain("TaskTab", dashboard);
        Assert.Contains("ProductionShellView.ApplyResponsiveLayout(width, height)", dashboardCode);
        Assert.Contains("ProductionShellView.GetWorkspaceView<TaskCenterView>(WorkspaceKind.Tasks)", dashboardCode);
        Assert.DoesNotContain("GamePicker", File.ReadAllText(taskPath));

        XNamespace xaml = "http://schemas.microsoft.com/winfx/2006/xaml";
        var dataGrid = task.Descendants().Single(element => element.Name.LocalName == "DataGrid"
            && element.Attribute(xaml + "Name")?.Value == "TaskGrid");
        Assert.DoesNotContain(dataGrid.Ancestors(), ancestor => ancestor.Name.LocalName == "StackPanel");
        Assert.Contains("<Setter Property=\"EnableRowVirtualization\" Value=\"True\"/>", File.ReadAllText(taskPath));
        Assert.Contains("x:Name=\"TaskPageScrollSurface\"", File.ReadAllText(taskPath));
        Assert.Contains("Grid x:Name=\"TaskPageScrollSurface\"", File.ReadAllText(taskPath));
        Assert.DoesNotContain("ScrollViewer x:Name=\"TaskPageScrollSurface\"", File.ReadAllText(taskPath));
        Assert.Contains("VerticalScrollBarVisibility=\"Auto\"", File.ReadAllText(taskPath));
        Assert.Contains("HorizontalScrollBarVisibility=\"Disabled\"", File.ReadAllText(taskPath));
        Assert.Contains("BasedOn=\"{StaticResource GscWorkspaceInspectorScrollViewer}\"", File.ReadAllText(taskPath));
        Assert.Contains("<DataTrigger Binding=\"{Binding SelectedTask}\" Value=\"{x:Null}\">", File.ReadAllText(taskPath));
        Assert.Contains("CopyTaskErrorCommand", File.ReadAllText(taskPath));
        Assert.Contains("RetryTaskCommand", File.ReadAllText(taskPath));
        Assert.Contains("CancelTaskCommand", File.ReadAllText(taskPath));

        var taskCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "TaskCenterView.xaml.cs"));
        Assert.Contains("TaskGrid.Height = double.NaN;", taskCode);
        Assert.Contains("TaskGrid.MaxHeight = double.PositiveInfinity;", taskCode);
        Assert.Contains("TaskPageScrollViewer", File.ReadAllText(taskPath));
        Assert.Contains("TaskPageScrollSurface.Height = pageContentHeight;", taskCode);
        Assert.Contains("TaskDetailScrollViewer.MaxHeight = showInspector", taskCode);
    }

    [LegacyProductionUiBaselineFact]
    public void TaskInspectorReleasesEmptyRightColumn()
    {
        Exception? exception = null;
        var emptyGutterWidth = -1d;
        var emptyInspectorWidth = -1d;
        var emptyStackedRowType = GridUnitType.Auto;
        var selectedGutterWidth = -1d;
        var selectedInspectorWidth = -1d;
        var selectedInspectorUnitType = GridUnitType.Auto;

        var thread = new Thread(() =>
        {
            try
            {
                var view = new TaskCenterView();
                var layout = (Grid)typeof(TaskCenterView)
                    .GetField("TaskWorkspaceLayout", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .GetValue(view)!;
                var grid = (DataGrid)typeof(TaskCenterView)
                    .GetField("TaskGrid", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .GetValue(view)!;

                view.TaskDetailScrollViewerElement.Visibility = Visibility.Collapsed;
                view.ApplyResponsiveLayout(1280, 720);
                emptyGutterWidth = layout.ColumnDefinitions[1].Width.Value;
                emptyInspectorWidth = layout.ColumnDefinitions[2].Width.Value;
                emptyStackedRowType = layout.RowDefinitions[3].Height.GridUnitType;

                var selected = new object();
                grid.ItemsSource = new[] { selected };
                grid.SelectedItem = selected;
                view.TaskDetailScrollViewerElement.Visibility = Visibility.Visible;
                view.ApplyResponsiveLayout(1280, 720);
                selectedGutterWidth = layout.ColumnDefinitions[1].Width.Value;
                selectedInspectorWidth = layout.ColumnDefinitions[2].Width.Value;
                selectedInspectorUnitType = layout.ColumnDefinitions[2].Width.GridUnitType;
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
        Assert.Equal(0, emptyGutterWidth);
        Assert.Equal(0, emptyInspectorWidth);
        Assert.Equal(GridUnitType.Pixel, emptyStackedRowType);
        Assert.Equal(14, selectedGutterWidth);
        Assert.True(selectedInspectorWidth > 0);
        Assert.Equal(GridUnitType.Star, selectedInspectorUnitType);
    }

    [LegacyProductionUiBaselineFact]
    public void TaskCompactInspectorDefaultsToDetailsButtonAndToggleOpen()
    {
        Exception? exception = null;
        var inspectorCollapsed = false;
        var buttonVisible = false;
        var opened = false;

        var thread = new Thread(() =>
        {
            try
            {
                var view = new TaskCenterView();
                var viewType = typeof(TaskCenterView);
                var grid = (DataGrid)viewType.GetField("TaskGrid", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var inspector = view.TaskDetailScrollViewerElement;
                var button = (GameSaveCenter.Playnite.Controls.Button)viewType.GetField("TaskCompactDetailsButton", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var selected = new object();
                grid.ItemsSource = new[] { selected };
                grid.SelectedItem = selected;

                view.ApplyResponsiveLayout(1024, 640);
                inspectorCollapsed = inspector.Visibility == Visibility.Collapsed;
                buttonVisible = button.Visibility == Visibility.Visible;

                viewType.GetMethod("OnTaskCompactDetailsClick", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(view, new object[] { button, new RoutedEventArgs() });
                opened = inspector.Visibility == Visibility.Visible && ((string)button.Content).Contains("收起");
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
        Assert.True(inspectorCollapsed);
        Assert.True(buttonVisible);
        Assert.True(opened);
    }

    [Fact]
    public void TaskGridReservesFourRowsAndCompactInspectorKeepsBottomInset()
    {
        Exception? exception = null;
        var desktopGridMinHeight = 0d;
        var desktopGridExpectedMinHeight = 0d;
        var compactGridMinHeight = 0d;
        var compactGridExpectedMinHeight = 0d;
        var openedCompactGridMinHeight = 0d;
        var compactInspectorMaxHeight = 0d;

        var thread = new Thread(() =>
        {
            try
            {
                var view = new TaskCenterView();
                var viewType = typeof(TaskCenterView);
                var grid = (DataGrid)viewType.GetField("TaskGrid", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var button = (GameSaveCenter.Playnite.Controls.Button)viewType.GetField("TaskCompactDetailsButton", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;

                view.ApplyResponsiveLayout(1280, 800);
                desktopGridExpectedMinHeight = TableDensityPolicy.CalculateMinimumGridHeight(view);
                desktopGridMinHeight = grid.MinHeight;

                view.ApplyResponsiveLayout(960, 640);
                compactGridExpectedMinHeight = TableDensityPolicy.CalculateMinimumGridHeight(view);
                compactGridMinHeight = grid.MinHeight;
                var selected = new object();
                grid.ItemsSource = new[] { selected };
                grid.SelectedItem = selected;
                view.ApplyResponsiveLayout(960, 640);
                viewType.GetMethod("OnTaskCompactDetailsClick", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(view, new object[] { button, new RoutedEventArgs() });
                openedCompactGridMinHeight = grid.MinHeight;
                compactInspectorMaxHeight = view.TaskDetailScrollViewerElement.MaxHeight;
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
        Assert.Equal(desktopGridExpectedMinHeight, desktopGridMinHeight);
        Assert.Equal(compactGridExpectedMinHeight, compactGridMinHeight);
        Assert.Equal(compactGridExpectedMinHeight, openedCompactGridMinHeight);
        Assert.Equal(136, compactInspectorMaxHeight);
    }

    [LegacyProductionUiBaselineFact]
    public void TaskInspectorRestoresAfterCompactResize()
    {
        Exception? exception = null;
        var wideVisible = false;
        var compactCollapsed = false;
        var restoredVisible = false;
        var restoredButtonHidden = false;

        var thread = new Thread(() =>
        {
            try
            {
                var view = new TaskCenterView();
                var viewType = typeof(TaskCenterView);
                var grid = (DataGrid)viewType.GetField("TaskGrid", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var inspector = view.TaskDetailScrollViewerElement;
                var button = (GameSaveCenter.Playnite.Controls.Button)viewType.GetField("TaskCompactDetailsButton", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var selected = new object();
                grid.ItemsSource = new[] { selected };
                grid.SelectedItem = selected;

                view.ApplyResponsiveLayout(1280, 800);
                wideVisible = inspector.Visibility == Visibility.Visible;

                view.ApplyResponsiveLayout(1024, 640);
                compactCollapsed = inspector.Visibility == Visibility.Collapsed;

                view.ApplyResponsiveLayout(1280, 800);
                restoredVisible = inspector.Visibility == Visibility.Visible;
                restoredButtonHidden = button.Visibility == Visibility.Collapsed;
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
        Assert.True(wideVisible);
        Assert.True(compactCollapsed);
        Assert.True(restoredVisible);
        Assert.True(restoredButtonHidden);
    }

    [LegacyProductionUiBaselineFact]
    public void TaskGameFilterMovesIntoMoreFiltersOnCompactPanes()
    {
        Exception? exception = null;
        var compactInMore = false;
        var compactExpanderVisible = false;
        var wideInMain = false;
        var wideExpanderCollapsed = false;

        var thread = new Thread(() =>
        {
            try
            {
                var view = new TaskCenterView();
                var viewType = typeof(TaskCenterView);
                var filters = (Grid)viewType.GetField("TaskFiltersPanel", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var moreHost = (Grid)viewType.GetField("TaskMoreFiltersHost", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var moreGroups = (WrapPanel)viewType.GetField("TaskMoreFilterGroupsHost", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var moreExpander = (Expander)viewType.GetField("TaskMoreFiltersExpander", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var gameFilterGroup = (StackPanel)viewType.GetField("TaskGameFilterGroup", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var gameFilter = (ComboBox)viewType.GetField("TaskGameFilterComboBox", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;

                view.ApplyResponsiveLayout(700, 640);
                compactInMore = moreGroups.Children.Contains(gameFilterGroup) && ReferenceEquals(gameFilter.Parent, gameFilterGroup);
                compactExpanderVisible = moreExpander.Visibility == Visibility.Visible;

                view.ApplyResponsiveLayout(1280, 720);
                wideInMain = filters.Children.Contains(gameFilterGroup) && ReferenceEquals(gameFilter.Parent, gameFilterGroup);
                wideExpanderCollapsed = moreExpander.Visibility == Visibility.Collapsed;
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
        Assert.True(compactInMore);
        Assert.True(compactExpanderVisible);
        Assert.True(wideInMain);
        Assert.True(wideExpanderCollapsed);
    }

    [LegacyProductionUiBaselineFact]
    public void MediaInspectorReleasesEmptyRightColumn()
    {
        Exception? exception = null;
        var emptyGutterWidth = -1d;
        var emptyInspectorWidth = -1d;
        var emptyStackedRowType = GridUnitType.Auto;
        var selectedGutterWidth = -1d;
        var selectedInspectorWidth = -1d;
        var selectedInspectorUnitType = GridUnitType.Auto;
        var emptyCompactRowType = GridUnitType.Auto;
        var selectedCompactRowType = GridUnitType.Pixel;

        var thread = new Thread(() =>
        {
            try
            {
                var view = new MediaCenterView();
                var layout = (Grid)typeof(MediaCenterView)
                    .GetField("MediaCurrentLayout", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .GetValue(view)!;

                view.MediaInspectorScrollViewerElement.Visibility = Visibility.Collapsed;
                view.ApplyResponsiveLayout(1280, 720);
                emptyGutterWidth = layout.ColumnDefinitions[1].Width.Value;
                emptyInspectorWidth = layout.ColumnDefinitions[2].Width.Value;
                emptyStackedRowType = layout.RowDefinitions[3].Height.GridUnitType;

                view.MediaInspectorScrollViewerElement.Visibility = Visibility.Visible;
                view.ApplyResponsiveLayout(1280, 720);
                selectedGutterWidth = layout.ColumnDefinitions[1].Width.Value;
                selectedInspectorWidth = layout.ColumnDefinitions[2].Width.Value;
                selectedInspectorUnitType = layout.ColumnDefinitions[2].Width.GridUnitType;

                view.MediaInspectorScrollViewerElement.Visibility = Visibility.Collapsed;
                view.ApplyResponsiveLayout(1024, 640);
                emptyCompactRowType = layout.RowDefinitions[3].Height.GridUnitType;

                view.MediaInspectorScrollViewerElement.Visibility = Visibility.Visible;
                view.ApplyResponsiveLayout(1024, 640);
                selectedCompactRowType = layout.RowDefinitions[3].Height.GridUnitType;
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
        Assert.Equal(0, emptyGutterWidth);
        Assert.Equal(0, emptyInspectorWidth);
        Assert.Equal(GridUnitType.Pixel, emptyStackedRowType);
        Assert.Equal(14, selectedGutterWidth);
        Assert.True(selectedInspectorWidth > 0);
        Assert.Equal(GridUnitType.Star, selectedInspectorUnitType);
        Assert.Equal(GridUnitType.Pixel, emptyCompactRowType);
        Assert.Equal(GridUnitType.Auto, selectedCompactRowType);
    }

    [Fact]
    public void MediaSourceRulesUseAVisibleWideFormAndResponsiveStackedList()
    {
        var repositoryRoot = FindRepositoryRoot();
        var mediaPath = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MediaCenterView.xaml");
        var media = XDocument.Parse(File.ReadAllText(mediaPath));
        var tabItem = media.Descendants().Single(element => element.Name.LocalName == "TabItem" && element.Attribute("Header")?.Value == "来源规则");
        var xamlName = XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml");

        // The source tab uses a three-column wide layout: visible form, gutter, and
        // rules list. The code-behind collapses the gutter and stacks both surfaces
        // when the host is narrow.
        var rows = tabItem.Descendants().Where(element => element.Name.LocalName == "RowDefinition").ToArray();
        Assert.Equal(2, rows.Length);
        Assert.Equal("*", rows[0].Attribute("Height")?.Value);
        Assert.Equal("0", rows[1].Attribute("Height")?.Value);
        var layout = tabItem.Descendants().Single(element => element.Attribute(xamlName)?.Value == "MediaSourceLayout");
        var columns = layout.Elements().Single(element => element.Name.LocalName == "Grid.ColumnDefinitions").Elements().ToArray();
        Assert.Equal(3, columns.Length);
        Assert.Equal("1.1*", columns[0].Attribute("Width")?.Value);
        Assert.Equal("14", columns[1].Attribute("Width")?.Value);

        // The rule list frame wraps its content: no MinHeight=220 filler, a responsive
        // MaxHeight guardrail, and Top alignment so the star row absorbs the empty space.
        var sourceList = tabItem.Descendants().Single(element => element.Name.LocalName == "ListBox" && element.Attribute("ItemsSource")?.Value == "{Binding MediaSources}");
        var frame = sourceList.Ancestors().First(ancestor =>
            ancestor.Name.LocalName == "Border" &&
            ancestor.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value == "MediaSourceRulesFrame");
        Assert.Equal("1", frame.Attribute("Grid.Row")?.Value);
        Assert.Equal("0", frame.Attribute("MinHeight")?.Value);
        Assert.Equal("520", frame.Attribute("MaxHeight")?.Value);
        Assert.Equal("Top", frame.Attribute("VerticalAlignment")?.Value);
        Assert.DoesNotContain(tabItem.Descendants(), element =>
            element.Name.LocalName == "Border" && element.Attribute("MinHeight")?.Value == "220");

        // The form is visible by default (no collapsed Expander); the ListBox owns an
        // internal Auto scrollbar bounded by the frame MaxHeight.
        Assert.DoesNotContain(tabItem.Descendants(), element => element.Name.LocalName == "Expander");
        Assert.Contains("x:Name=\"MediaSourceFormCard\"", File.ReadAllText(mediaPath));
        Assert.Equal("Auto", sourceList.Attributes().FirstOrDefault(attribute => attribute.Name.LocalName == "ScrollViewer.VerticalScrollBarVisibility")?.Value);
        Assert.Contains("ScrollViewer.CanContentScroll=\"True\"", File.ReadAllText(mediaPath));
        Assert.Contains("VirtualizingPanel.VirtualizationMode=\"Recycling\"", File.ReadAllText(mediaPath));
        Assert.Contains("暂无媒体来源规则", File.ReadAllText(mediaPath));
        Assert.Contains("x:Name=\"MediaSourceFields\"", File.ReadAllText(mediaPath));
        Assert.Contains("AddMediaSourceCommand", File.ReadAllText(mediaPath));
        Assert.Contains("UpdateMediaSourceCommand", File.ReadAllText(mediaPath));
        Assert.Contains("DeleteMediaSourceCommand", File.ReadAllText(mediaPath));
    }

    [LegacyProductionUiBaselineFact]
    public void MediaCompactInspectorDefaultsToDetailsButtonAndToggleOpen()
    {
        Exception? exception = null;
        var inspectorCollapsed = false;
        var buttonVisible = false;
        var opened = false;

        var thread = new Thread(() =>
        {
            try
            {
                var view = new MediaCenterView();
                var viewType = typeof(MediaCenterView);
                var list = (ListBox)viewType.GetField("MediaGrid", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var inspector = view.MediaInspectorScrollViewerElement;
                var button = (GameSaveCenter.Playnite.Controls.Button)viewType.GetField("MediaCompactDetailsButton", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var selected = new object();
                list.ItemsSource = new[] { selected };
                list.SelectedItem = selected;

                view.ApplyResponsiveLayout(1024, 640);
                inspectorCollapsed = inspector.Visibility == Visibility.Collapsed;
                buttonVisible = button.Visibility == Visibility.Visible;

                viewType.GetMethod("OnMediaCompactDetailsClick", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(view, new object[] { button, new RoutedEventArgs() });
                opened = inspector.Visibility == Visibility.Visible && ((string)button.Content).Contains("收起");
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
        Assert.True(inspectorCollapsed);
        Assert.True(buttonVisible);
        Assert.True(opened);
    }

    [Fact]
    public void MediaInspectorReturnsWhenWideLayoutIsRestoredAfterCompactResize()
    {
        Exception? exception = null;
        var restored = false;
        var restoredWidth = 0d;

        var thread = new Thread(() =>
        {
            try
            {
                var view = new MediaCenterView();
                var viewType = typeof(MediaCenterView);
                var list = (ListBox)viewType.GetField("MediaGrid", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var layout = (Grid)viewType.GetField("MediaCurrentLayout", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var selected = new object();
                list.ItemsSource = new[] { selected };
                list.SelectedItem = selected;

                view.ApplyResponsiveLayout(1200, 720);
                view.ApplyResponsiveLayout(804, 480);
                view.ApplyResponsiveLayout(1200, 720);

                restored = view.MediaInspectorScrollViewerElement.Visibility == Visibility.Visible;
                restoredWidth = layout.ColumnDefinitions[2].Width.Value;
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
        Assert.True(restored);
        Assert.True(restoredWidth > 0);
    }

    [LegacyProductionUiBaselineFact]
    public void MaintenanceDeviceCompactInspectorTogglesToUsableHeight()
    {
        Exception? exception = null;
        var inspectorCollapsed = false;
        var buttonVisible = false;
        var opened = false;
        var usableHeight = false;

        var thread = new Thread(() =>
        {
            try
            {
                var view = new MaintenanceView();
                var viewType = typeof(MaintenanceView);
                var grid = (DataGrid)viewType.GetField("MaintenanceDeviceGrid", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var inspector = (ScrollViewer)viewType.GetField("MaintenanceDeviceInspectorScrollViewer", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var button = (GameSaveCenter.Playnite.Controls.Button)viewType.GetField("MaintenanceDeviceCompactDetailsButton", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;
                var selected = new object();
                grid.ItemsSource = new[] { selected };
                grid.SelectedItem = selected;

                view.ApplyResponsiveLayout(1024, 640);
                inspectorCollapsed = inspector.Visibility == Visibility.Collapsed;
                buttonVisible = button.Visibility == Visibility.Visible;

                viewType.GetMethod("OnMaintenanceDeviceCompactDetailsClick", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(view, new object[] { button, new RoutedEventArgs() });
                opened = inspector.Visibility == Visibility.Visible && ((string)button.Content).Contains("收起");
                usableHeight = inspector.MaxHeight >= 180;
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
        Assert.True(inspectorCollapsed);
        Assert.True(buttonVisible);
        Assert.True(opened);
        Assert.True(usableHeight);
    }

    [Fact]
    public void EmptyDataSurfacesExplainNextStepsWithoutBreakingLocalScrolling()
    {
        var repositoryRoot = FindRepositoryRoot();
        var tokens = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "DesignTokens.xaml"));
        Assert.Contains("x:Key=\"GscEmptyStateText\"", tokens);
        Assert.Contains("IsHitTestVisible\" Value=\"False\"", tokens);

        var views = new[]
        {
            ("TaskCenterView.xaml", "TaskPageState"),
            ("SaveCenterView.xaml", "SaveHistoryHasNoRecords"),
            ("SaveCenterView.xaml", "SaveCandidates.Count"),
            ("MediaCenterView.xaml", "MediaView.IsEmpty"),
            ("MediaCenterView.xaml", "MediaInboxItems.Count"),
            ("MediaCenterView.xaml", "MediaSources.Count"),
            ("TrainerCenterView.xaml", "GameTools.Count"),
            ("TrainerCenterView.xaml", "TrainerCatalogResults.Count"),
            ("TrainerCenterView.xaml", "TrainerReleases.Count"),
            ("MaintenanceView.xaml", "Findings.Count"),
            ("MaintenanceView.xaml", "DeviceComparisons.Count"),
            ("MaintenanceView.xaml", "Audit.Count"),
            ("MaintenanceView.xaml", "ProcessMappings.Count"),
            ("MaintenanceView.xaml", "PathRemapPreview.Items.Count")
        };

        foreach (var (file, trigger) in views)
        {
            var text = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", file));
            Assert.True(
                text.Contains("BasedOn=\"{StaticResource GscEmptyStateText}\"") ||
                text.Contains("BasedOn=\"{StaticResource GscWorkspaceStatePresenter}\""),
                $"{file} must use a shared empty/state presenter.");
            Assert.Contains(trigger, text);
            Assert.Contains("IsHitTestVisible=\"False\"", text);
        }

        var xamlFiles = views.Select(x => x.Item1).Distinct().ToArray();
        foreach (var file in xamlFiles)
        {
            var document = XDocument.Parse(File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", file)));
            foreach (var overlay in document.Descendants().Where(element => element.Name.LocalName == "TextBlock" && element.Attribute("IsHitTestVisible")?.Value == "False"))
            {
                // An outer page StackPanel is a valid scroll host. The empty overlay must
                // instead share a Grid/Border viewport with its list so it does not become
                // another measured item that pushes the local scroll surface away. The
                // finite migration preview is intentionally a compact StackPanel row.
                var finitePathPreview = file == "MaintenanceView.xaml" &&
                                        overlay.ToString().IndexOf("暂无路径需要迁移", StringComparison.Ordinal) >= 0;
                if (!finitePathPreview)
                    Assert.NotEqual("StackPanel", overlay.Parent?.Name.LocalName);
            }
        }
    }

    [Fact]
    public void EveryMaintenanceDataGridHasAnEmptyStateOverlay()
    {
        var repositoryRoot = FindRepositoryRoot();
        var maintenancePath = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MaintenanceView.xaml");
        var maintenance = XDocument.Parse(File.ReadAllText(maintenancePath));

        // Diagnostics, cloud transfers, device, audit findings, audit log and process mappings tables all
        // own a centered, hit-test-free empty state so an empty page never shows a blank
        // DataGrid frame without explaining the next step.
        var dataGrids = maintenance.Descendants().Where(element => element.Name.LocalName == "DataGrid").ToArray();
        Assert.Equal(9, dataGrids.Length);
        foreach (var grid in dataGrids)
        {
            var overlay = grid.Parent?.Elements().FirstOrDefault(element =>
                element.Attribute("IsHitTestVisible")?.Value == "False" &&
                element.DescendantsAndSelf().Any(child =>
                    child.Name.LocalName == "TextBlock" &&
                    child.ToString().Contains("BasedOn=\"{StaticResource GscEmptyStateText}\"")));
            Assert.NotNull(overlay);
            Assert.Contains("BasedOn=\"{StaticResource GscEmptyStateText}\"", overlay!.ToString());
            if (grid.Attribute("Tag")?.Value != "FiniteViewport")
                Assert.DoesNotContain(overlay.Ancestors(), ancestor => ancestor.Name.LocalName == "StackPanel");
        }
    }

    [LegacyProductionUiBaselineFact]
    public void EveryDashboardViewModelCommandRemainsReachableFromTheRedesignedDashboard()
    {
        var repositoryRoot = FindRepositoryRoot();
        var dashboard = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml"));
        var workspaceUi = string.Join("\n", new[] { "OverviewView.xaml", "SaveCenterView.xaml", "TrainerCenterView.xaml", "MediaCenterView.xaml", "TaskCenterView.xaml", "MaintenanceView.xaml" }
            .Select(name => File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", name))))
            + File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "TrainerCenterView.xaml.cs"));
        var viewModel = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "ViewModels", "DashboardViewModel.cs"));
        var commands = Regex.Matches(viewModel, @"public ICommand (?<name>[A-Za-z0-9_]+Command) \{ get; \}");

        Assert.NotEmpty(commands);
        foreach (Match match in commands)
        {
            var command = match.Groups["name"].Value;
            Assert.True(
                dashboard.Contains("Command=\"{Binding " + command)
                || dashboard.Contains("Command=\"{Binding DataContext." + command)
                || workspaceUi.Contains("Command=\"{Binding " + command)
                || workspaceUi.Contains("Command=\"{Binding DataContext." + command)
                || workspaceUi.Contains(command),
                "重构后的 Dashboard 缺少可访问命令入口：" + command);
        }
    }

    [Fact]
    public void DeferredDashboardCallbacksAreProtectedDuringPlayniteUnload()
    {
        var repositoryRoot = FindRepositoryRoot();
        var dashboardCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml.cs"));
        var settingsCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Settings", "GameSaveCenterSettingsView.xaml.cs"));

        Assert.Contains("private void BeginUiSafely(Action action, DispatcherPriority priority)", dashboardCode);
        Assert.Contains("Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished", dashboardCode);
        Assert.Contains("Dispatcher.BeginInvoke(new Action(() =>", dashboardCode);
        Assert.Contains("ignored a deferred Dashboard UI callback failure", dashboardCode);
        Assert.Contains("catch (InvalidOperationException ex)", dashboardCode);
        Assert.Contains("BeginUiSafely(() => OnViewModelPropertyChanged(sender, e)", dashboardCode);
        Assert.Contains("BeginUiSafely(PlayEntranceAnimation, DispatcherPriority.Loaded)", dashboardCode);
        Assert.Contains("if (!IsLoaded) return;", dashboardCode);
        Assert.Contains("private bool BeginUiSafely(Action action, DispatcherPriority priority)", settingsCode);
        Assert.Contains("Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished", settingsCode);
        Assert.Contains("private void QueueAdaptiveThemeUpdate()", settingsCode);
        Assert.Contains("if (!IsLoaded || adaptiveThemePending) return;", settingsCode);
        Assert.Contains("adaptiveThemePending = false;", settingsCode);
        Assert.Contains("QueueAdaptiveThemeUpdate();", settingsCode);
        Assert.Contains("SystemParameters.StaticPropertyChanged += OnSystemParametersChanged;", dashboardCode);
        Assert.Contains("SystemParameters.StaticPropertyChanged -= OnSystemParametersChanged;", dashboardCode);
        Assert.Contains("private void OnSystemParametersChanged(object? sender, PropertyChangedEventArgs e)", dashboardCode);
        Assert.Contains("ApplyAdaptiveTheme();", dashboardCode);
        Assert.Contains("SystemParameters.StaticPropertyChanged += OnSystemParametersChanged;", settingsCode);
        Assert.Contains("SystemParameters.StaticPropertyChanged -= OnSystemParametersChanged;", settingsCode);
        Assert.Contains("private void OnSystemParametersChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)", settingsCode);
        Assert.Contains("skipped a translate animation because the visual was unavailable", dashboardCode);
        Assert.Contains("skipped a scale animation because the visual was unavailable", dashboardCode);
    }

    [Fact]
    public void AsyncUiEventBoundariesDoNotLeakFailuresIntoThePlayniteDispatcher()
    {
        var repositoryRoot = FindRepositoryRoot();
        var dashboardCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml.cs"));
        var viewModelCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "ViewModels", "DashboardViewModel.cs"));
        var pluginCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "GameSaveCenterPlugin.cs"));

        // DispatcherTimer is an async-void WPF event boundary, so it must have a final catch even
        // though the current view-model refresh implementation also reports its own failures.
        Assert.Contains("private async void OnRefreshTimerTick", dashboardCode);
        Assert.Contains("background refresh timer failed", dashboardCode);

        // RelayCommand accepts an Action, therefore cancellation must be fire-and-forget only
        // through a Task that guards confirmation, Worker IPC, and the final refresh.
        Assert.Contains("_ = CancelSelectedTaskAsync()", viewModelCode);
        Assert.Contains("private async Task CancelSelectedTaskAsync()", viewModelCode);
        Assert.DoesNotContain("private async void CancelSelectedTask()", viewModelCode);
        Assert.Contains("catch (Exception ex)", viewModelCode);
        Assert.DoesNotContain("private async void Run(Func<Task> action)", viewModelCode);
        Assert.Contains("private async Task RunAsync(Func<Task> action)", viewModelCode);
        Assert.Contains("Observe(RunAsync(action))", viewModelCode);
        Assert.Contains("TaskContinuationOptions.OnlyOnFaulted", viewModelCode);
        Assert.Contains("failed to present dashboard command error", viewModelCode);

        // Plugin lifecycle hooks and settings persistence are also called from host/timer void
        // boundaries. Keep their work as observable Tasks so a notification failure cannot
        // escape from an async-void continuation into Playnite.
        Assert.DoesNotContain("public async void ApplySettingsAsync()", pluginCode);
        Assert.Contains("Settings changes do not change the Playnite game descriptors", pluginCode);
        Assert.Contains("await ApplySettingsCoreAsync().ConfigureAwait(false);", pluginCode);
        Assert.DoesNotContain("private async void PollTaskNotifications()", pluginCode);
        Assert.DoesNotContain("private async void FireAndForget", pluginCode);
        Assert.Contains("private async Task PollTaskNotificationsAsync()", pluginCode);
        Assert.Contains("private async Task StartWorkerAndScheduleSynchronizationAsync()", pluginCode);
        Assert.Contains("public Task SynchronizeFromDashboardAsync()", pluginCode);
        Assert.Contains("await plugin.SynchronizeFromDashboardAsync();", viewModelCode);
        Assert.Contains("synchronizationTask != null && !synchronizationTask.IsCompleted", pluginCode);
        Assert.Contains("largeLibraryStartupSyncNotBeforeUtc", pluginCode);
        Assert.Contains("await Task.Delay(quietDelay, lifetimeCancellation.Token).ConfigureAwait(false);", pluginCode);
        Assert.Contains("first-run libraries eventually synchronize", pluginCode);
        Assert.Contains("private async Task SynchronizeLoopAsync()", pluginCode);
        Assert.Contains("TimeSpan.FromMilliseconds(180)", pluginCode);
        Assert.Contains("synchronizationRequested", pluginCode);
        Assert.Contains("var initialDelay = observedCount >= LargeLibraryThreshold || observedCount == 0", pluginCode);
        Assert.Contains("TimeSpan.FromSeconds(60)", pluginCode);
        Assert.Contains("TimeSpan.FromSeconds(15)", pluginCode);
        Assert.Contains("ConfigureLargeLibraryStartupGate();", pluginCode);
        Assert.Contains("private async Task WaitForLibraryReadyAndStartWorkerAsync()", pluginCode);
        Assert.Contains("Playnite game database is not ready at application start", pluginCode);
        Assert.Contains("private void ConfigureLargeLibraryStartupGate()", pluginCode);
        Assert.Contains("TaskContinuationOptions.OnlyOnFaulted", pluginCode);
        Assert.Contains("failed to present a background operation error", pluginCode);
    }

    [Fact]
    public void LargeLibraryStartupRendersCacheWithoutKillingBusyWorker()
    {
        var repositoryRoot = FindRepositoryRoot();
        var viewModelCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "ViewModels", "DashboardViewModel.cs"));
        var launcherCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Infrastructure", "WorkerLauncher.cs"));

        Assert.Contains("Observe(InitializeAsync())", viewModelCode);
        Assert.DoesNotContain("Run(InitializeAsync)", viewModelCode);
        Assert.Contains("WaitForHealthAsync(TimeSpan.FromSeconds(45), expectedVersion, expectedBuildIdentity)", launcherCode);
        Assert.Contains("WaitForHealthAsync", launcherCode);
        Assert.Contains("var startupDeadline = DateTime.UtcNow + TimeSpan.FromSeconds(30);", launcherCode);
        Assert.Contains("while (DateTime.UtcNow < startupDeadline)", launcherCode);
        Assert.Contains("ProbeHealthAsync(TimeSpan.FromMilliseconds(650), expectedVersion, expectedBuildIdentity)", launcherCode);
        Assert.DoesNotContain("for (var i = 0; i < 120; i++)", launcherCode);
    }

    [Fact]
    public void VeryLargeLibraryKeepsBusyWorkerInsteadOfKillingItAfterPingTimeout()
    {
        var repositoryRoot = FindRepositoryRoot();
        var pluginCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "GameSaveCenterPlugin.cs"));
        var launcherCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Infrastructure", "WorkerLauncher.cs"));

        Assert.Contains("terminateUnhealthyProcess: !IsVeryLargeLibrary()", pluginCode);
        Assert.Contains("bool terminateUnhealthyProcess = true", launcherCode);
        Assert.Contains("var existingBusyProcess = false;", launcherCode);
        Assert.Contains("existingBusyProcess = !process.HasExited;", launcherCode);
        Assert.Contains("已保留现有进程，稍后可重试", launcherCode);
        Assert.Contains("if (existingBusyProcess)", launcherCode);
        Assert.Contains("if (currentCount > observedGameCount)", pluginCode);
        Assert.Contains("private void ObserveGameCount(int currentCount)", pluginCode);
        Assert.Contains("ObserveGameCount(games.Count)", pluginCode);
        Assert.DoesNotContain("observedGameCount = games.Count", pluginCode);
        Assert.DoesNotContain("observedGameCount = PlayniteApi.Database.Games.Count", pluginCode);
        Assert.Contains("return observedGameCount >= VeryLargeLibraryThreshold;", pluginCode);
    }

    [Fact]
    public void WorkerHandshakeRejectsHealthyStaleVersionBeforeLargeLibraryReuse()
    {
        var repositoryRoot = FindRepositoryRoot();
        var launcherCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Infrastructure", "WorkerLauncher.cs"));
        var pluginCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "GameSaveCenterPlugin.cs"));
        var dispatcherCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Worker", "Ipc", "IpcRequestDispatcher.cs"));
        var dtoPath = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Contracts", "WorkerDtos.cs");
        var clientPath = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Ipc", "WorkerIpcClient.cs");
        var compatibilityPath = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Contracts", "ProtocolCompatibility.cs");

        Assert.True(File.Exists(dtoPath));
        Assert.True(File.Exists(compatibilityPath));
        Assert.Contains("WorkerHandshakeDto", File.ReadAllText(dtoPath));
        Assert.Contains("MinimumSupportedProtocolVersion", File.ReadAllText(dtoPath));
        Assert.Contains("BuildIdentity", File.ReadAllText(dtoPath));
        Assert.Contains("HandshakeAsync", File.ReadAllText(clientPath));
        Assert.Contains("ProtocolCompatibility.IsCompatible", File.ReadAllText(clientPath));
        Assert.Contains("MessageTypes.Handshake", dispatcherCode);
        Assert.Contains("WorkerPingDto", dispatcherCode);
        Assert.Contains("expectedVersion", launcherCode);
        Assert.Contains("expectedBuildIdentity", launcherCode);
        Assert.Contains("IsBuildIdentityCompatible", launcherCode);
        Assert.Contains("ProbeHealthAsync", launcherCode);
        Assert.Contains("expectedVersion: Assembly.GetExecutingAssembly().GetName().Version?.ToString()", pluginCode);
        Assert.Contains("expectedBuildIdentity: BuildIdentity.ForAssembly", pluginCode);
        Assert.Contains("HealthProbe.VersionIncompatible", launcherCode);
        Assert.Contains("HealthProbe.BuildIdentityIncompatible", launcherCode);
        Assert.Contains("HealthProbe.UnknownBuildIdentity", launcherCode);
        Assert.Contains("实际构建身份=", launcherCode);
    }

    [Fact]
    public void WorkerLaunchLogRecordsExpectedVersionForStaleInstallationDiagnostics()
    {
        var repositoryRoot = FindRepositoryRoot();
        var launcherCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Infrastructure", "WorkerLauncher.cs"));

        Assert.Contains("expectedVersionLabel", launcherCode);
        Assert.Contains("expected GameSaveCenter Worker version", launcherCode);
        Assert.Contains("AppendLog(logPath", launcherCode);
    }

    [Fact]
    public void WorkerDuplicateNormalExitReusesHealthyExistingInstance()
    {
        var repositoryRoot = FindRepositoryRoot();
        var launcherCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Infrastructure", "WorkerLauncher.cs"));

        Assert.Contains("var exitCode = worker.ExitCode;", launcherCode);
        Assert.Contains("var existingProbe = await WaitForHealthAsync(", launcherCode);
        Assert.Contains("if (exitCode == 0 && existingProbe.IsHealthy)", launcherCode);
        Assert.Contains("Worker 启动进程退出码 0，但已有健康实例，复用现有 Worker。", launcherCode);
        Assert.Contains("Interlocked.CompareExchange(ref runningWorker, null, worker);", launcherCode);
        Assert.Contains("Worker 启动进程已退出，退出码 {exitCode}", launcherCode);
    }

    [Fact]
    public void PlayniteShutdownStopsOnlyTheWorkerOwnedByThisPluginInstance()
    {
        var repositoryRoot = FindRepositoryRoot();
        var launcherCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Infrastructure", "WorkerLauncher.cs"));
        var pluginCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "GameSaveCenterPlugin.cs"));

        Assert.Contains("private volatile bool shutdownRequested;", launcherCode);
        Assert.Contains("Interlocked.Exchange(ref runningWorker, null)", launcherCode);
        Assert.Contains("public void StopOwnedWorker()", launcherCode);
        Assert.Contains("worker.Kill();", launcherCode);
        Assert.Contains("lifetimeCancellation.Cancel();", pluginCode);
        Assert.Contains("StopTaskNotificationMonitor();", pluginCode);
        Assert.Contains("launcher.StopOwnedWorker();", pluginCode);
    }

    [Fact]
    public void PlayniteShutdownStopsQueuedCallbacksBeforeTheyTouchWorkerOrUi()
    {
        var repositoryRoot = FindRepositoryRoot();
        var pluginCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "GameSaveCenterPlugin.cs"));

        Assert.Contains("if (lifetimeCancellation.IsCancellationRequested) return;", pluginCode);
        Assert.Contains("private async Task PollTaskNotificationsAsync()", pluginCode);
        Assert.Contains("await synchronizationGate.WaitAsync(lifetimeCancellation.Token)", pluginCode);
        Assert.Contains("if (choice.HasValue && !lifetimeCancellation.IsCancellationRequested)", pluginCode);
        Assert.Contains("WorkerIpcCancellationReason.HostShutdown", pluginCode);
        Assert.Contains("lifetimeCancellation.Token);", pluginCode);
        Assert.Contains("if (lifetimeCancellation.IsCancellationRequested) return;\n            try\n            {\n                Observe(operation());", pluginCode);
    }

    [Fact]
    public void LargeLibraryDashboardStartsDescriptorSynchronizationWithoutBlockingTheFirstPaint()
    {
        var repositoryRoot = FindRepositoryRoot();
        var viewModelCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "ViewModels", "DashboardViewModel.cs"));
        var pluginCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "GameSaveCenterPlugin.cs"));

        Assert.Contains("private volatile int observedGameCount;", pluginCode);
        Assert.Contains("public bool IsLargeLibraryForUi => observedGameCount >= 100;", pluginCode);
        Assert.Contains("private CancellationTokenSource? initialSynchronizationCancellation;", viewModelCode);
        Assert.Contains("private long deferredUiWorkGeneration;", viewModelCode);
        Assert.Contains("Interlocked.Increment(ref deferredUiWorkGeneration);", viewModelCode);
        Assert.Contains("Interlocked.Read(ref deferredUiWorkGeneration)", viewModelCode);
        Assert.Contains("CancelInitialSynchronization();", viewModelCode);
        Assert.Contains("_ = RefreshAfterSynchronizationAsync(TimeSpan.Zero, generation);", viewModelCode);
        Assert.Contains("await plugin.SynchronizeFromDashboardAsync();", viewModelCode);
        Assert.Contains("catch (OperationCanceledException) when (cancellation.IsCancellationRequested)", viewModelCode);
        Assert.Contains("await RefreshCoreAsync(false, TimeSpan.FromSeconds(5));", viewModelCode);
        Assert.Contains("private async Task ListenForTaskEventsWhenReadyAsync(CancellationToken token)", viewModelCode);
        Assert.Contains("await Task.Delay(TimeSpan.FromSeconds(60), token)", viewModelCode);
    }

    [Fact]
    public void LargeLibraryPrewarmsWorkerWithoutBlockingDashboardOnLudusaviVersion()
    {
        var repositoryRoot = FindRepositoryRoot();
        var pluginCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "GameSaveCenterPlugin.cs"));
        var dashboardService = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Worker", "Services", "DashboardService.cs"));

        Assert.Contains("Prewarming Worker for large Playnite library", pluginCode);
        Assert.Contains("FireAndForget(StartWorkerAndScheduleSynchronizationAsync);", pluginCode);
        Assert.Contains("prewarming Worker while keeping catalog synchronization deferred", pluginCode);
        Assert.Contains("var ludusaviVersion = _cachedLudusaviVersion;", dashboardService);
        Assert.Contains("QueueLudusaviVersionRefresh();", dashboardService);
        Assert.DoesNotContain("await GetLudusaviVersionAsync(token)", dashboardService);
    }

    [Fact]
    public void SettingsStoragePolicyFieldsUseASafeCompactSingleColumnLayout()
    {
        var repositoryRoot = FindRepositoryRoot();
        var settings = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Settings", "GameSaveCenterSettingsView.xaml"));
        var settingsCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Settings", "GameSaveCenterSettingsView.xaml.cs"));
        var renderHarness = File.ReadAllText(Path.Combine(repositoryRoot, "tests", "GameSaveCenter.RenderHarness", "Program.cs"));

        Assert.Contains("x:Name=\"StorageFormatFields\" Columns=\"2\"", settings);
        Assert.Contains("x:Name=\"StorageNumericFields\" Columns=\"3\"", settings);
        Assert.Contains("Path=\"FullBackupLimit\" UpdateSourceTrigger=\"LostFocus\"", settings);
        Assert.Contains("Path=\"DifferentialBackupLimit\" UpdateSourceTrigger=\"LostFocus\"", settings);
        Assert.Contains("Path=\"CompressionLevel\" UpdateSourceTrigger=\"LostFocus\"", settings);
        Assert.Contains("StorageFormatFields.Columns = twoColumns ? 2 : 1", settingsCode);
        Assert.Contains("StorageNumericFields.Columns = formWidth >= 720 ? 3 : formWidth >= 480 ? 2 : 1", settingsCode);
    }

    [Fact]
    public void SettingsUsesSharedResponsiveFieldGroupsWithoutShrinkingNumericInputs()
    {
        var repositoryRoot = FindRepositoryRoot();
        var settings = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Settings", "GameSaveCenterSettingsView.xaml"));
        var settingsCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Settings", "GameSaveCenterSettingsView.xaml.cs"));

        Assert.Contains("x:Name=\"AppearanceFields\" Columns=\"2\"", settings);
        Assert.Contains("x:Name=\"AutomationIntervalFields\" settings:GameSaveCenterSettingsView.SearchTerms=\"自动化 间隔 默认 游玩 进程 检测 管理面板 刷新\" Columns=\"3\"", settings);
        var redesign = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "Redesign.xaml"));
        Assert.Contains("x:Name=\"SettingsScroller\"", redesign);
        Assert.Contains("Style=\"{DynamicResource GscPageScrollViewer}\"", redesign);
        Assert.Contains("VerticalScrollBarVisibility=\"Auto\"", redesign);
        Assert.Contains("HorizontalScrollBarVisibility=\"Disabled\"", redesign);
        Assert.Contains("Path=\"DefaultBackupIntervalMinutes\" UpdateSourceTrigger=\"LostFocus\"", settings);
        Assert.Contains("Path=\"ProcessPollingSeconds\" UpdateSourceTrigger=\"LostFocus\"", settings);
        Assert.Contains("Path=\"DashboardRefreshSeconds\" UpdateSourceTrigger=\"LostFocus\"", settings);
        Assert.Contains("AppearanceFields.Columns = twoColumns ? 2 : 1", settingsCode);
        Assert.Contains("var layoutWidth = SettingsShell.ActualWidth > 0", settingsCode);
        Assert.Contains("var contentWidth = Math.Max(320, layoutWidth - horizontalMargin * 2 - 40);", settingsCode);
        Assert.Contains("AutomationIntervalFields.Columns = expanded && formWidth >= 930 ? 3 : formWidth >= 650 ? 2 : 1", settingsCode);
        // 核心工具路径字段保持单列全宽行（路径可读性），不再参与两列网格切换。
        Assert.Contains("x:Name=\"CoreToolFields\"", settings);
        Assert.DoesNotContain("CoreToolFields.Columns", settingsCode);
    }

    [Fact]
    public void SettingsPathFieldsAreFullWidthReadableRowsPreservingEveryBinding()
    {
        var repositoryRoot = FindRepositoryRoot();
        var settings = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Settings", "GameSaveCenterSettingsView.xaml"));

        foreach (var binding in new[]
        {
            "WorkerExecutable", "LudusaviExecutable", "LudusaviBackupDirectory",
            "RcloneExecutable", "RcloneDestination", "MediaArchiveDirectory", "LocalMirrorPath"
        })
        {
            Assert.Contains($"Text=\"{{Binding {binding}, UpdateSourceTrigger=PropertyChanged}}\"", settings);
        }

        Assert.Contains("x:Name=\"CoreToolFields\"", settings);
        Assert.DoesNotContain("x:Name=\"CoreToolFields\" Columns=\"2\"", settings);
        Assert.DoesNotContain("HorizontalScrollBarVisibility=\"Auto\"", settings);
        Assert.Contains("Worker 执行任务；Playnite 负责设置入口和游戏事件。路径支持环境变量与相对路径，保存后由 Worker 校验。", settings);
        Assert.DoesNotContain("#FFFFFF", settings);
        Assert.DoesNotContain("#000000", settings);
        Assert.DoesNotContain("#1E1E1E", settings);
    }

    [Fact]
    public void SettingsSectionRhythmUsesTitlePlusCaptionRowsForToggles()
    {
        var repositoryRoot = FindRepositoryRoot();
        var settings = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Settings", "GameSaveCenterSettingsView.xaml"));

        Assert.Contains("页面淡入、滑动、悬停与按钮按压反馈", settings);
        Assert.Contains("只用于侧栏、浮层和固定环境光，不应用到滚动内容", settings);
        Assert.Contains("管理面板未打开时也可执行已配置任务", settings);
        Assert.Contains("识别 Steam、Xbox、启动器和 MOD 管理器外部启动", settings);
        Assert.Contains("对未匹配游戏记录启动前/退出后文件差异，生成候选路径", settings);
        Assert.Contains("源文件删除不会删除归档", settings);
        Assert.Contains("管理面板关闭时也会监测", settings);
        Assert.Contains("IsChecked=\"{Binding EnableUiAnimations}\"", settings);
        Assert.Contains("IsChecked=\"{Binding EnableGlassEffects}\"", settings);
        Assert.Contains("IsChecked=\"{Binding AutoStartWorker}\"", settings);
        Assert.Contains("IsChecked=\"{Binding EnableProcessDetection}\"", settings);
        Assert.Contains("IsChecked=\"{Binding EnableSessionSavePathDetection}\"", settings);
        Assert.Contains("IsChecked=\"{Binding EnableMediaSync}\"", settings);
        Assert.Contains("IsChecked=\"{Binding EnableTaskNotifications}\"", settings);
        Assert.Contains("IsChecked=\"{Binding SafeModeEnabled}\"", settings);
        Assert.Contains("暂停自动备份、自动媒体同步、云端上传和工具自动启动；手动操作仍可用", settings);
        Assert.Contains("Checked=\"OnVisualSettingChanged\" Unchecked=\"OnVisualSettingChanged\"", settings);
    }

    [Fact]
    public void MaintenanceShowsSafeModeBannerBoundToSnapshot()
    {
        var repositoryRoot = FindRepositoryRoot();
        var maintenance = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MaintenanceView.xaml"));

        Assert.Contains("Snapshot.SafeModeEnabled", maintenance);
        Assert.Contains("安全模式已开启：自动备份、自动媒体同步、云端上传和工具自动启动已暂停；手动操作仍可用。", maintenance);
        Assert.Contains("RunIntegrityCheckCommand", maintenance);
        Assert.Contains("Binding IntegritySummary", maintenance);
        Assert.Contains("CreateMetadataBackupCommand", maintenance);
        Assert.Contains("Binding MetadataBackupSummary", maintenance);
        Assert.Contains("RebuildRepositoryCommand", maintenance);
        Assert.Contains("Binding RepositoryRebuildSummary", maintenance);
        Assert.Contains("RunPathRemapCommand", maintenance);
        Assert.Contains("Binding PathRemapOldRoot", maintenance);
        Assert.Contains("Binding PathRemapNewRoot", maintenance);
        Assert.Contains("Binding PathRemapSummary", maintenance);
        Assert.Contains("ReconcileTasksCommand", maintenance);
        Assert.Contains("Binding TaskReconcileSummary", maintenance);
    }

    [Fact]
    public void CompactToolbarPreservesEveryActionThroughAnAccessibleIconOnlyMode()
    {
        var repositoryRoot = FindRepositoryRoot();
        var dashboard = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml"));
        var dashboardCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml.cs"));

        Assert.Contains("x:Name=\"TopRefreshButton\"", dashboard);
        Assert.Contains("Style=\"{DynamicResource GscIconOnlyToolbarButton}\"", dashboard);
        Assert.DoesNotContain("x:Name=\"TopRefreshLabel\"", dashboard);
        Assert.Contains("AutomationProperties.Name=\"刷新全部状态\"", dashboard);
        Assert.Contains("ToolTip=\"刷新全部状态\"", dashboard);
        Assert.Contains("Command=\"{Binding RefreshCommand}\"", dashboard);

        foreach (var action in new[]
        {
            ("TopBackupAllButton", "TopBackupAllLabel", "备份全部游戏", "BackupAllCommand"),
            ("TopMediaSyncButton", "TopMediaSyncLabel", "同步媒体", "SyncMediaCommand"),
            ("TopTrainerImportButton", "TopTrainerImportLabel", "导入修改器", "ImportTrainerCommand"),
            ("TopTrainerCatalogButton", "TopTrainerCatalogLabel", "刷新目录", "SyncTrainerCatalogCommand"),
            ("TopDiagnosticsButton", "TopDiagnosticsLabel", "刷新诊断", "RefreshDiagnosticsCommand")
        })
        {
            Assert.Contains($"x:Name=\"{action.Item1}\"", dashboard);
            Assert.Contains($"x:Name=\"{action.Item2}\"", dashboard);
            Assert.Contains($"AutomationProperties.Name=\"{action.Item3}\"", dashboard);
            Assert.Contains($"ToolTip=\"{action.Item3}\"", dashboard);
            Assert.Contains($"Command=\"{{Binding {action.Item4}}}\"", dashboard);
            Assert.Contains($"{action.Item2}.Visibility = labelVisibility;", dashboardCode);
        }

        // These buttons contain an icon-plus-label Grid, so they must opt out of the
        // shared text-only ContentTemplate or WPF renders the Grid type name.
        foreach (var visualButton in new[]
        {
            ("TopBackupAllButton", "GscRedesignPrimaryHeaderVisualButton"),
            ("TopMediaSyncButton", "GscRedesignHeaderVisualButton"),
            ("TopTrainerImportButton", "GscRedesignHeaderVisualButton"),
            ("TopTrainerCatalogButton", "GscRedesignHeaderVisualButton"),
            ("TopDiagnosticsButton", "GscRedesignHeaderVisualButton"),
            ("ToggleGameBrowserButton", "GscRedesignHeaderVisualButton")
        })
        {
            Assert.Contains($"x:Name=\"{visualButton.Item1}\" Style=\"{{StaticResource {visualButton.Item2}}}\"", dashboard);
        }

        var redesign = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "Redesign.xaml"));
        Assert.Contains("x:Key=\"GscRedesignHeaderVisualButton\"", redesign);
        Assert.Contains("x:Key=\"GscRedesignPrimaryHeaderVisualButton\"", redesign);
        Assert.Contains("<Setter Property=\"ContentTemplate\" Value=\"{x:Null}\"/>", redesign);

        var shell = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "AcrylicProductionShellView.xaml"));
        Assert.Contains("x:Name=\"GameContextButton\" Style=\"{DynamicResource GscRedesignGameContextButton}\"", shell);
        Assert.Contains("x:Name=\"CompactGameSelector\" Style=\"{StaticResource GscRedesignGameContextButton}\"", dashboard);
        var redesignDocument = XDocument.Parse(redesign);
        var gameContextStyle = redesignDocument.Descendants().Single(element =>
            element.Name.LocalName == "Style" && element.Attribute(XName.Get("Key", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value == "GscRedesignGameContextButton");
        Assert.Contains(gameContextStyle.Descendants(), element =>
            element.Name.LocalName == "Setter"
            && element.Attribute("Property")?.Value == "ContentTemplate"
            && element.Attribute("Value")?.Value == "{x:Null}");
        Assert.Contains(gameContextStyle.Descendants(), element => element.Name.LocalName == "ContentPresenter");

        Assert.Contains("SetToolbarLabelsVisible(layout.IsToolbarLabelsVisible);", dashboardCode);
        Assert.Contains("var labelVisibility = visible ? Visibility.Visible : Visibility.Collapsed;", dashboardCode);
    }

    [Fact]
    public void DashboardToastTimersAreReleasedOnUnloadAndCapacityEviction()
    {
        var repositoryRoot = FindRepositoryRoot();
        var dashboardCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml.cs"));

        Assert.Contains("private readonly Dictionary<Border, DispatcherTimer> toastTimers", dashboardCode);
        Assert.Contains("ClearToasts();", dashboardCode);
        Assert.Contains("while (ToastHost.Children.Count > 4", dashboardCode);
        Assert.Contains("RemoveToast(expired);", dashboardCode);
        Assert.Contains("foreach (var timer in toastTimers.Values) timer.Stop();", dashboardCode);
        Assert.Contains("toastTimers.Clear();", dashboardCode);
        Assert.Contains("StopToastTimer(card, timer);", dashboardCode);
        Assert.Contains("foreach (var card in cards)\n                RemoveToast(card);", dashboardCode);
        Assert.Contains("card.BeginAnimation(OpacityProperty, null);", dashboardCode);
        Assert.Contains("translate.BeginAnimation(TranslateTransform.XProperty, null);", dashboardCode);
    }

    [Fact]
    public void AccentBrandMarksUseTheComputedOnAccentForegroundInEveryTheme()
    {
        var repositoryRoot = FindRepositoryRoot();
        var dashboard = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml"));
        var settings = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Settings", "GameSaveCenterSettingsView.xaml"));
        var palette = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Infrastructure", "AdaptiveThemePalette.cs"));

        Assert.DoesNotContain("Fill=\"White\"", dashboard);
        Assert.DoesNotContain("Stroke=\"White\"", dashboard);
        Assert.DoesNotContain("Foreground=\"White\"", settings);
        Assert.Contains("GscOnAccentTextBrush", dashboard);
        Assert.Contains("GscOnAccentTextBrush", settings);
        Assert.Contains("resources[\"GscOnAccentTextBrush\"]", palette);
    }

    [Fact]
    public void SemanticStatusColorsAreLocalDynamicResourcesInHighContrast()
    {
        var repositoryRoot = FindRepositoryRoot();
        var dashboard = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml"));
        var dashboardCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml.cs"));
        var settings = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Settings", "GameSaveCenterSettingsView.xaml"));
        var palette = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Infrastructure", "AdaptiveThemePalette.cs"));

        Assert.DoesNotContain("{StaticResource GscInfoBrush}", dashboard + settings);
        Assert.DoesNotContain("{StaticResource GscSuccessBrush}", dashboard + settings);
        Assert.DoesNotContain("{StaticResource GscWarningBrush}", dashboard + settings);
        Assert.DoesNotContain("{StaticResource GscErrorBrush}", dashboard + settings);
        Assert.DoesNotContain("{StaticResource GscRowHoverStrongBrush}", dashboard);
        Assert.Contains("resources[\"GscInfoBrush\"]", palette);
        Assert.Contains("resources[\"GscSuccessBrush\"]", palette);
        Assert.Contains("resources[\"GscWarningBrush\"]", palette);
        Assert.Contains("resources[\"GscErrorBrush\"]", palette);
        Assert.Contains("resources[\"GscTableAlternateRowBrush\"]", palette);
        Assert.Contains("resources[\"GscRowHoverStrongBrush\"]", palette);
        Assert.Contains("resources[\"GscScrollThumbHoverBrush\"] = Brush(palette.IsHighContrast", palette);
        Assert.DoesNotContain("Color.FromArgb(166, 124, 92, 252)", palette);
        Assert.Contains("palette.IsHighContrast ? (byte)0", palette);
        Assert.Contains("SystemColors.ControlDarkColor", palette);
        Assert.Contains("SystemColors.HighlightColor", palette);
        Assert.Contains("ApplyRuntimeThemeResources(Resources, palette", dashboardCode);
        Assert.Contains("ApplyRuntimeThemeResources(workspaceView.Resources, palette", dashboardCode);
        Assert.Contains("GetLegacyCompatibilityWorkspaceViews()", dashboardCode);
        foreach (var workspaceName in new[]
                 {
                     "OverviewWorkspaceView", "MediaWorkspaceView", "MaintenanceWorkspaceView",
                     "SaveWorkspaceView", "TrainerWorkspaceView", "TaskWorkspaceView"
                 })
        {
            Assert.Contains($"yield return {workspaceName};", dashboardCode);
        }
        Assert.Contains("var warning = highContrast", palette);
        Assert.Contains("? primaryText", palette);
    }

    [Fact]
    public void DemoCorePaletteWinsOverHostNeutralBrushesOutsideHighContrast()
    {
        var repositoryRoot = FindRepositoryRoot();
        var palette = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Infrastructure", "AdaptiveThemePalette.cs"));
        var settingsCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Settings", "GameSaveCenterSettingsView.xaml.cs"));

        Assert.Contains("public static void ApplyDemoCoreResources(ResourceDictionary resources, bool isDark)", palette);
        Assert.Contains("if (highContrast)\n                return;", palette);
        Assert.Contains("ApplyDemoCoreResources(resources, palette.IsDark, palette.IsHighContrast);", palette);
        Assert.Contains("ApplyDemoCoreResources(Resources, palette.IsDark, palette.IsHighContrast);", settingsCode);
        Assert.Contains("Color.FromArgb(0xEE, 0x26, 0x2B, 0x36)", palette);
        Assert.Contains("Color.FromArgb(0xF5, 0xFF, 0xFF, 0xFF)", palette);
        Assert.Contains("resources[\"GscTableHeaderBrush\"] = Brush(tableHeader);", palette);
        Assert.Contains("resources[\"GscScrollThumbBrush\"] = Brush(scrollThumb);", palette);
        Assert.Contains("resources[\"GscErrorTintBrush\"] = Brush(WithAlpha(error, isDark ? 0.20 : 0.12));", palette);
    }

    [Fact]
    public void SharedDisclosureChevronUsesDemoRotationTiming()
    {
        var repositoryRoot = FindRepositoryRoot();
        var tokens = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "DesignTokens.xaml"));

        Assert.Contains("x:Key=\"GscDisclosureCardExpander\"", tokens);
        Assert.Contains("Storyboard.TargetName=\"Chevron\"", tokens);
        Assert.Contains("To=\"0\" Duration=\"{StaticResource GscMotionFast}\"", tokens);
        Assert.Contains("To=\"-90\" Duration=\"{StaticResource GscMotionFast}\"", tokens);
        Assert.Contains("GscExpandedStateToChevronAngleConverter", tokens);
        Assert.Contains("RelativeSource AncestorType={x:Type ToggleButton}", tokens);
        Assert.Contains("Condition Property=\"IsEnabled\" Value=\"False\"", tokens);
        Assert.Contains("GscDisclosureCard", tokens);
        Assert.Contains("<Setter Property=\"Background\" Value=\"{DynamicResource GscControlFillBrush}\"/>", tokens);
        Assert.Contains("Background=\"{TemplateBinding Background}\"", tokens);
        Assert.Contains("BorderBrush=\"{TemplateBinding BorderBrush}\"", tokens);
    }

    [Fact]
    public void SharedDataGridUsesDemoBodyAndCaptionFontTokens()
    {
        var repositoryRoot = FindRepositoryRoot();
        var tokens = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "DesignTokens.xaml"));
        var typography = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "Typography.xaml"));
        var production = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "WpfUiProduction.xaml"));

        Assert.Contains("Themes/Typography.xaml", tokens);
        Assert.Contains("Noto Sans SC", typography);
        Assert.Contains("Segoe UI Variable Text, Segoe UI, Microsoft YaHei UI", typography);
        Assert.Contains("Segoe UI Variable Display, Segoe UI, Microsoft YaHei UI", typography);
        Assert.Contains("x:Key=\"GscPageTitleFontSize\">22", typography);
        Assert.Contains("x:Key=\"GscDisplayTitleFontSize\">28", typography);
        Assert.Contains("x:Key=\"GscSectionFontSize\">16", typography);
        Assert.Contains("x:Key=\"GscBodyFontSize\">14", typography);
        Assert.Contains("x:Key=\"GscCaptionFontSize\">12", typography);
        Assert.Contains("x:Key=\"GscTypographyPageTitle\"", typography);
        Assert.Contains("x:Key=\"GscTypographySectionTitle\"", typography);
        Assert.Contains("x:Key=\"GscTypographyBody\"", typography);
        Assert.Contains("x:Key=\"GscTypographyCaption\"", typography);
        Assert.Contains("x:Key=\"GscTypographyCode\"", typography);
        Assert.Contains("x:Key=\"GscDisplayTitle\"", typography);
        Assert.Contains("x:Key=\"GscPageTitle\"", typography);
        Assert.Contains("x:Key=\"GscSectionTitle\"", typography);
        Assert.Contains("x:Key=\"GscBodyText\"", typography);
        Assert.Contains("x:Key=\"GscCaptionText\"", typography);
        Assert.Contains("x:Key=\"GscNumericText\"", typography);
        Assert.Contains("x:Key=\"GscCodeText\"", typography);
        Assert.Contains("<Setter Property=\"Opacity\" Value=\"1\"/>", typography);
        Assert.Contains("<Setter Property=\"TextOptions.TextHintingMode\" Value=\"Fixed\"/>", typography);
        Assert.Contains("<Setter Property=\"SnapsToDevicePixels\" Value=\"True\"/>", typography);
        Assert.Contains("<Setter Property=\"UseLayoutRounding\" Value=\"True\"/>", typography);
        Assert.Contains("<Style TargetType=\"TextBlock\">", typography);
        Assert.Contains("<Style TargetType=\"Button\">", typography);
        Assert.Contains("<Style TargetType=\"TextBox\">", typography);
        Assert.Contains("<Setter Property=\"FontFamily\" Value=\"{DynamicResource GscUiFontFamily}\"/>", production);
        Assert.Contains("<Setter Property=\"FontSize\" Value=\"{DynamicResource GscBodyFontSize}\"/>", production);
        Assert.Contains("<Setter Property=\"FontSize\" Value=\"{DynamicResource GscCaptionFontSize}\"/>", production);
        Assert.Contains("<Setter Property=\"FontWeight\" Value=\"Medium\"/>", production);
        Assert.Contains("<Setter Property=\"FontFamily\" Value=\"{DynamicResource GscUiFontFamily}\"/>", production);
        Assert.Contains("<Setter Property=\"FontSize\" Value=\"{DynamicResource GscBodyFontSize}\"/>", production);
    }

    [Fact]
    public void WorkspaceTableHeadersShareTheReadingSurfaceWithoutDividerBands()
    {
        var repositoryRoot = FindRepositoryRoot();
        var production = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "WpfUiProduction.xaml"));
        var task = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "TaskCenterView.xaml"));
        var media = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MediaCenterView.xaml"));
        var maintenance = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MaintenanceView.xaml"));
        var dashboard = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml"));

        Assert.Contains("A table frame owns one continuous reading surface", production);
        Assert.Contains("<Setter Property=\"Background\" Value=\"Transparent\"/>", production);
        Assert.Contains("<Setter Property=\"BorderThickness\" Value=\"0\"/>", production);
        Assert.DoesNotContain("<Setter Property=\"Background\" Value=\"{DynamicResource GscTableHeaderBrush}\"/>", task + media + maintenance + dashboard);
    }

    [Fact]
    public void SharedListBoxItemsStayRoundedAndKeyboardFocusable()
    {
        var repositoryRoot = FindRepositoryRoot();
        var production = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "WpfUiProduction.xaml"));
        var redesign = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "Redesign.xaml"));
        var trainer = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "TrainerCenterView.xaml"));

        Assert.Contains("<Style TargetType=\"ListBoxItem\">", production);
        Assert.Contains("<Style TargetType=\"ListBox\">", production);
        Assert.Contains("ScrollViewer.VerticalScrollBarVisibility\" Value=\"Auto\"", production);
        Assert.Contains("VirtualizingPanel.VirtualizationMode\" Value=\"Recycling\"", production);
        Assert.Contains("ScrollViewer.PanningMode\" Value=\"VerticalOnly\"", production);
        Assert.Contains("KeyboardNavigation.TabNavigation\" Value=\"Local\"", production);
        Assert.Contains("FocusVisualStyle\" Value=\"{DynamicResource GscSharedFocusVisual}\"", production);
        Assert.Contains("CornerRadius=\"8\"", production);
        Assert.Contains("Property=\"Margin\" Value=\"0,0,4,0\"", production);
        Assert.DoesNotContain("CornerRadius=\"{DynamicResource GscCornerSmall}\"", production);
        Assert.DoesNotContain("CornerRadius=\"{Binding Tag", production);
        Assert.DoesNotContain("CornerRadius=\"{Binding Tag", File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml")));
        Assert.Contains("Value=\"{DynamicResource GscRowHoverBrush}\"", production);
        Assert.DoesNotContain("FocusVisualStyle\" Value=\"{x:Null}\"", trainer);
        Assert.Contains("FocusVisualStyle\" Value=\"{DynamicResource GscSharedFocusVisual}\"", trainer);
        Assert.Contains("x:Key=\"GscRedesignGameContextButton\"", redesign);
        Assert.Contains("x:Key=\"GscRedesignSettingsTabItem\"", redesign);
        Assert.Contains("FocusVisualStyle\" Value=\"{DynamicResource GscSharedFocusVisual}\"", redesign);
    }

    [Fact]
    public void DemoCardAliasesKeepReadingSurfacesFlatAndConsistent()
    {
        var repositoryRoot = FindRepositoryRoot();
        var redesign = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "Redesign.xaml"));

        Assert.Contains("x:Key=\"GscReadingCardStyle\"", redesign);
        Assert.Contains("CornerRadius\" Value=\"{StaticResource GscGeometryCornerCard}\"", redesign);
        Assert.Contains("RoundedClipBehavior.ClipToRoundedCorners\" Value=\"True\"", redesign);
        Assert.Contains("Padding\" Value=\"18\"", redesign);
        Assert.Contains("Effect\" Value=\"{x:Null}\"", redesign);
        Assert.Contains("x:Key=\"GscSubCardStyle\"", redesign);
        Assert.Contains("CornerRadius\" Value=\"{StaticResource GscGeometryCornerDenseCard}\"", redesign);
        Assert.Contains("x:Key=\"GscFloatingCardStyle\"", redesign);
        Assert.Contains("CornerRadius\" Value=\"{StaticResource GscGeometryCornerHeader}\"", redesign);
        Assert.Contains("CornerRadius=\"{StaticResource GscGeometryCornerDenseCard}\"", redesign);
    }

    [Fact]
    public void SettingsAsyncFeedbackDoesNotTargetAnUnloadedPlaynitePage()
    {
        var repositoryRoot = FindRepositoryRoot();
        var settingsCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Settings", "GameSaveCenterSettingsView.xaml.cs"));

        Assert.Contains("Unloaded += OnUnloaded;", settingsCode);
        Assert.Contains("private bool CanPresentUiFeedback => IsLoaded", settingsCode);
        Assert.Contains("if (!CanPresentUiFeedback) return;", settingsCode);
        Assert.Contains("SettingsShell.BeginAnimation(UIElement.OpacityProperty, null);", settingsCode);
        Assert.Contains("private async Task ObserveUiOperationAsync", settingsCode);
        Assert.Contains("GameSaveCenter could not present settings feedback.", settingsCode);
    }

    [Fact]
    public void ResponsiveLayoutsCoalesceResizeStormsWithoutUpdatingUnloadedViews()
    {
        var repositoryRoot = FindRepositoryRoot();
        var dashboardCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml.cs"));
        var settingsCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Settings", "GameSaveCenterSettingsView.xaml.cs"));

        foreach (var source in new[] { dashboardCode, settingsCode })
        {
            Assert.Contains("private bool responsiveLayoutPending;", source);
            Assert.Contains("private Size pendingResponsiveSize;", source);
            Assert.Contains("private void QueueResponsiveLayout(Size size)", source);
            Assert.Contains("if (responsiveLayoutPending) return;", source);
            Assert.Contains("DispatcherPriority.Render", source);
            Assert.Contains("if (!IsLoaded) return;", source);
        }
    }

    [Fact]
    public void ResponsiveShellReclaimsCompactPaddingForWorkspaceScrollRows()
    {
        var repositoryRoot = FindRepositoryRoot();
        var dashboard = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml"));
        var dashboardCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml.cs"));
        var productionShell = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "AcrylicProductionShellView.xaml.cs"));
        var productionShellMarkup = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "AcrylicProductionShellView.xaml"));

        Assert.Contains("x:Name=\"ProductionShellView\"", dashboard);
        Assert.Contains("Visibility=\"Collapsed\"", dashboard.Substring(dashboard.IndexOf("x:Name=\"DashboardDemoShell\"", StringComparison.Ordinal)));
        Assert.Contains("x:Name=\"MainPageHost\"", productionShellMarkup);
        Assert.Contains("PageHost.Content = page", productionShell);
        Assert.Contains("view.ApplyResponsiveHeight(height, layout.OverviewUsesStackedColumns)", productionShell);
        Assert.Contains("ApplyResponsiveLayout(width, height)", productionShell);
        Assert.Contains("ProductionShellView.Attach(viewModel)", dashboardCode);
    }

    [Fact]
    public void DashboardKeepsTheDemoShellAtItsCommonMinimumWidth()
    {
        var repositoryRoot = FindRepositoryRoot();
        var dashboardCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml.cs"));
        var coordinatorCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Infrastructure", "ResponsiveLayoutCoordinator.cs"));

        // The demo shell declares 1040x700 DIP as its minimum common window. At that
        // width the production shell must retain readable labels and the single-row header.
        Assert.Contains("var mode = layout.Mode;", dashboardCode);
        Assert.Contains("width >= 1280 ? LayoutMode.Expanded", coordinatorCode);
        Assert.Contains(": width >= 1040 ? LayoutMode.Standard", coordinatorCode);
        Assert.Contains(": width >= 960 ? LayoutMode.Compact", coordinatorCode);
        Assert.Contains("var iconSidebar = layout.IsIconSidebar;", dashboardCode);
    }

    [Fact]
    public void DashboardViewModelEventsFollowTheLoadedViewLifecycle()
    {
        var repositoryRoot = FindRepositoryRoot();
        var dashboardCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml.cs"));
        var viewModelCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "ViewModels", "DashboardViewModel.cs"));

        Assert.Contains("private bool viewModelSubscribed;", dashboardCode);
        Assert.Contains("SubscribeViewModel();", dashboardCode);
        Assert.Contains("UnsubscribeViewModel();", dashboardCode);
        Assert.Contains("viewModel.StartPlayniteGameStartedSubscription();", dashboardCode);
        Assert.Contains("viewModel.StopPlayniteGameStartedSubscription();", dashboardCode);
        Assert.Contains("gamePickerPersistenceCancellation = null;", viewModelCode);
        Assert.Contains("persistence.Dispose();", viewModelCode);
        Assert.Contains("private readonly PlayniteGameStartedSubscription playniteGameStartedSubscription;", viewModelCode);
        Assert.Contains("if (!playniteGameStartedSubscription.IsSubscribed) return;", viewModelCode);
        Assert.Contains("private void SubscribeViewModel()", dashboardCode);
        Assert.Contains("private void UnsubscribeViewModel()", dashboardCode);
        Assert.Contains("viewModel.PropertyChanged -= OnViewModelPropertyChanged;", dashboardCode);
        Assert.Contains("viewModel.AttentionCenterRequested -= OnAttentionCenterRequested;", dashboardCode);
    }

    [Fact]
    public void ToastElevationFallsBackToAnOpaqueAccessibleSurface()
    {
        var repositoryRoot = FindRepositoryRoot();
        var dashboardCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml.cs"));
        var redesign = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "Redesign.xaml"));

        Assert.Contains("x:Key=\"GscRedesignFeedbackToastCard\"", redesign);
        Assert.Contains("Style = (Style)Resources[\"GscRedesignFeedbackToastCard\"]", dashboardCode);
        Assert.Contains("x:Key=\"GscRedesignFeedbackToastMessage\"", redesign);
        Assert.Contains("Style = (Style)Resources[\"GscRedesignFeedbackToastMessage\"]", dashboardCode);
        Assert.DoesNotContain("new System.Windows.Media.Effects.DropShadowEffect", dashboardCode);
    }

    [Fact]
    public void BackgroundWorkerCollectionUpdatesRespectThePlayniteDispatcherLifecycle()
    {
        var repositoryRoot = FindRepositoryRoot();
        var viewModelCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "ViewModels", "DashboardViewModel.cs"));

        Assert.Contains("if (dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished) return;", viewModelCode);
        Assert.Contains("dispatcher.Invoke(action, DispatcherPriority.DataBind);", viewModelCode);
        Assert.Contains("catch (Exception ex) when (!(ex is OutOfMemoryException) && !(ex is StackOverflowException))", viewModelCode);
        Assert.Contains("skipped a Dashboard UI collection update because the callback failed or the dispatcher is unavailable", viewModelCode);
    }

    [Fact]
    public void InitialSynchronizationCancellationToleratesCompletionRace()
    {
        var repositoryRoot = FindRepositoryRoot();
        var viewModelCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "ViewModels", "DashboardViewModel.cs"));

        Assert.Contains("try { pending.Cancel(); }", viewModelCode);
        Assert.Contains("catch (ObjectDisposedException)", viewModelCode);
        Assert.Contains("The unload is already", viewModelCode);
    }

    [Fact]
    public void PluginNotificationAndConfirmationDispatchRespectPlayniteShutdown()
    {
        var repositoryRoot = FindRepositoryRoot();
        var pluginCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "GameSaveCenterPlugin.cs"));

        Assert.Contains("private bool TryInvokeUi(Action action, string operation)", pluginCode);
        Assert.Contains("if (dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished) return false;", pluginCode);
        Assert.Contains("if (dispatcher.CheckAccess())", pluginCode);
        Assert.Contains("dispatcher.Invoke(action, DispatcherPriority.DataBind);", pluginCode);
        Assert.Contains("catch (Exception ex) when (!(ex is OutOfMemoryException) && !(ex is StackOverflowException))", pluginCode);
        Assert.Contains("if (!TryInvokeUi(() => UiConfirmationRequested?.Invoke(this, args), \"confirmation request\"))", pluginCode);
        Assert.Contains("return false;", pluginCode);
        Assert.Contains("if (!TryInvokeUi(() => handler(this, args), \"notification request\")) return false;", pluginCode);
        Assert.Contains("skipped {operation} because the UI callback failed or the dispatcher is unavailable", pluginCode);
    }

    [Fact]
    public void NativeConfirmationFallbackAlsoRunsInsideTheUiBoundary()
    {
        var repositoryRoot = FindRepositoryRoot();
        var pluginCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "GameSaveCenterPlugin.cs"));

        Assert.Contains("var result = System.Windows.MessageBoxResult.No;", pluginCode);
        Assert.Contains("() => result = PlayniteApi.Dialogs.ShowMessage(message, title, System.Windows.MessageBoxButton.YesNo)", pluginCode);
        Assert.Contains("\"native confirmation\"", pluginCode);
        Assert.Contains("if (!TryInvokeUi(", pluginCode);
    }

    [Fact]
    public void LargeLibrarySynchronizationWaitsForAnInteractiveSurface()
    {
        var repositoryRoot = FindRepositoryRoot();
        var pluginCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "GameSaveCenterPlugin.cs"));

        Assert.Contains("private volatile bool interactiveSurfaceOpened;", pluginCode);
        Assert.Contains("private void RequestLibrarySynchronization(string reason)", pluginCode);
        Assert.Contains("var currentGameCount = GetPlayniteGameCount(\"library callback\");", pluginCode);
        Assert.Contains("ObserveGameCount(currentGameCount);", pluginCode);
        Assert.Contains("if (currentGameCount == 0)", pluginCode);
        Assert.Contains("if (!interactiveSurfaceOpened && IsLargeLibrary())", pluginCode);
        Assert.Contains("catalog synchronization is deferred until GameSaveCenter is opened", pluginCode);
        Assert.Contains("interactiveSurfaceOpened = true;", pluginCode);
        Assert.Contains("Opened = CreateDashboardViewSafely", pluginCode);
    }

    [Fact]
    public void LargeLibraryReadinessProbeNeverEagerlyStartsWorkerAfterASettledPartialSnapshot()
    {
        var repositoryRoot = FindRepositoryRoot();
        var pluginCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "GameSaveCenterPlugin.cs"));

        // A 900+ Playnite library may be published in several partial callbacks. Once the
        // settled probe sees 100 or more entries, the Worker may be prewarmed, but catalog
        // synchronization must still wait for explicit user intent.
        Assert.Contains("if (gameCount >= LargeLibraryThreshold)", pluginCode);
        Assert.Contains("prewarming Worker while keeping catalog synchronization deferred until explicit user intent", pluginCode);
        Assert.Contains("private const int LargeLibraryThreshold = 100", pluginCode);
    }

    [Fact]
    public void LargeLibraryDashboardStopsHiddenNotificationPollingWhenDetached()
    {
        var repositoryRoot = FindRepositoryRoot();
        var pluginCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "GameSaveCenterPlugin.cs"));
        var dashboardCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml.cs"));

        Assert.Contains("public void StopTaskNotificationMonitor()", pluginCode);
        Assert.Contains("taskNotificationTimer = null;", pluginCode);
        Assert.Contains("if (plugin.IsLargeLibraryForUi)", dashboardCode);
        Assert.Contains("plugin.StopTaskNotificationMonitor();", dashboardCode);
    }

    [Fact]
    public void LargeLibraryTaskNotificationsDoNotOpenAWorkerLongPollBeforeTheDashboardIsOpened()
    {
        var repositoryRoot = FindRepositoryRoot();
        var pluginCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "GameSaveCenterPlugin.cs"));

        Assert.Contains("private bool taskNotificationMonitorDeferred;", pluginCode);
        Assert.Contains("if (taskNotificationTimer != null || taskNotificationMonitorDeferred && !interactiveSurfaceOpened)", pluginCode);
        Assert.Contains("if ((observedGameCount == 0 || observedGameCount >= LargeLibraryThreshold) && !interactiveSurfaceOpened)", pluginCode);
        Assert.Contains("Deferring task notification monitor until GameSaveCenter is opened", pluginCode);
        Assert.Contains("taskNotificationMonitorDeferred = false;", pluginCode);
        Assert.Contains("interactiveSurfaceOpened = true;", pluginCode); // 预览版：打开即设计壳
    }

    [Fact]
    public void LargeLibraryStartupDefersWorkerUntilExplicitUserIntent()
    {
        var repositoryRoot = FindRepositoryRoot();
        var pluginCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "GameSaveCenterPlugin.cs"));

        Assert.Contains("Prewarming Worker for large Playnite library", pluginCode);
        Assert.Contains("if (IsLargeLibrary())", pluginCode);
        Assert.Contains("return new DashboardView(this);", pluginCode);
        Assert.DoesNotContain("return new Design.DesignShellView();", pluginCode);
        Assert.Contains("catalog synchronization remains deferred until explicit user intent", pluginCode);
    }

    [Fact]
    public void VeryLargeLibrariesSyncDescriptorsAndKeepMatchingInTheWorkerQueue()
    {
        var repositoryRoot = FindRepositoryRoot();
        var pluginCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "GameSaveCenterPlugin.cs"));
        var viewModelCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "ViewModels", "DashboardViewModel.cs"));
        var catalogCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Worker", "Services", "GameCatalogService.cs"));

        Assert.Contains("VeryLargeLibraryThreshold = 500", pluginCode);
        Assert.Contains("descriptor synchronization until GameSaveCenter is opened", pluginCode);
        Assert.Contains("game installed in", pluginCode);
        Assert.DoesNotContain("Skipping automatic dashboard catalog synchronization for very large library", pluginCode);
        Assert.DoesNotContain("RefreshLargeLibraryCacheWhenWorkerReadyAsync", viewModelCode);
        Assert.Contains("GameCatalogService persists the changed", viewModelCode);
        Assert.Contains("await plugin.SynchronizeFromDashboardAsync();", viewModelCode);
        Assert.Contains("_ = RefreshAfterSynchronizationAsync(TimeSpan.Zero, generation);", viewModelCode);
        Assert.Contains("var cancellation = new CancellationTokenSource();", viewModelCode);
        Assert.Contains("initialSynchronizationCancellation = cancellation;", viewModelCode);
        Assert.Contains("cancellation.Dispose();", viewModelCode);
        Assert.Contains("VeryLargeLibraryBackgroundMatchBudget = 12", catalogCode);
        Assert.Contains("list.Count >= VeryLargeLibraryThreshold", catalogCode);
        Assert.Contains("if (games.Count >= LargeLibraryThreshold && !interactiveSurfaceOpened)", pluginCode);
        Assert.Contains("Playnite library is still empty", pluginCode);
    }

    [Fact]
    public void PreDashboardCatalogGuardCoversPartialLargeLibrariesAndDatabaseShutdowns()
    {
        var repositoryRoot = FindRepositoryRoot();
        var pluginCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "GameSaveCenterPlugin.cs"));

        // A partial 100–499 game snapshot must not start a catalog request merely because a
        // library callback arrived before the final 900+ snapshot. The count read itself is
        // also guarded because Playnite can close/swap its database during profile changes.
        Assert.Contains("if (games.Count >= LargeLibraryThreshold && !interactiveSurfaceOpened)", pluginCode);
        Assert.Contains("private int GetPlayniteGameCount(string reason)", pluginCode);
        Assert.Contains("retaining observed count", pluginCode);
        Assert.Contains("catch (Exception ex) when (!(ex is OutOfMemoryException) && !(ex is StackOverflowException))", pluginCode);
        Assert.Contains("return new DashboardView(this);", pluginCode);
        Assert.DoesNotContain("return new Design.DesignShellView();", pluginCode);
        Assert.Contains("GetSettingsView", pluginCode);
    }


    [Fact]
    public void FinalRedesignKeepsNavigationAndStatusCardsInsideCompactSidebarBounds()
    {
        var repositoryRoot = FindRepositoryRoot();
        var dashboard = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml"));
        var dashboardCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml.cs"));

        Assert.Contains("x:Name=\"SidebarWorkerCompactLabel\"", dashboard);
        Assert.Contains("x:Name=\"SidebarLudusaviCompactLabel\"", dashboard);
        Assert.Contains("x:Name=\"SidebarWorkerStatusCard\"", dashboard);
        Assert.Contains("x:Name=\"SidebarLudusaviStatusCard\"", dashboard);
        Assert.Contains("item.Width = visible ? double.NaN : 48", dashboardCode);
        Assert.Contains("item.Height = visible ? double.NaN : 48", dashboardCode);
        Assert.Contains("card.Width = expanded ? double.NaN : 48", dashboardCode);
        Assert.Contains("card.Height = expanded ? double.NaN : 50", dashboardCode);
        Assert.Contains("card.HorizontalAlignment = expanded ? HorizontalAlignment.Stretch : HorizontalAlignment.Center", dashboardCode);
        Assert.Contains("SidebarStatusPanel.HorizontalAlignment = visible ? HorizontalAlignment.Stretch : HorizontalAlignment.Center", dashboardCode);
        Assert.Contains("ContentPresenter HorizontalAlignment=\"{TemplateBinding HorizontalContentAlignment}\"", dashboard);
        Assert.Contains("x:Name=\"SidebarChrome\" Grid.Column=\"0\" Style=\"{StaticResource GscRedesignSidebarSurface}\" ClipToBounds=\"True\"", dashboard);
    }

    [Fact]
    public void FinalRedesignUsesExplicitHeaderRowsAndSharedGameContextAtEveryBreakpoint()
    {
        var repositoryRoot = FindRepositoryRoot();
        var dashboard = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml"));
        var dashboardCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml.cs"));
        var coordinatorCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Infrastructure", "ResponsiveLayoutCoordinator.cs"));

        Assert.Contains("x:Name=\"HeaderCompactActionsRow\"", dashboard);
        Assert.Contains("x:Name=\"TopActionsScroller\"", dashboard);
        Assert.Contains("x:Name=\"GameSwitcherHost\"", dashboard);
        Assert.Contains("x:Name=\"HeaderGamePickerColumn\"", dashboard);
        Assert.Contains("x:Name=\"CompactGameSelector\"", dashboard);
        Assert.Contains("x:Name=\"ToggleGameBrowserButton\"", dashboard);
        Assert.Contains("width >= 1280 ? LayoutMode.Expanded", coordinatorCode);
        Assert.Contains("width >= 1040 ? LayoutMode.Standard", coordinatorCode);
        Assert.Contains("width >= 960 ? LayoutMode.Compact", coordinatorCode);
        Assert.Contains("Grid.SetRow(TopActionsScroller, 2)", dashboardCode);
        Assert.Contains("Grid.SetColumnSpan(TopActionsScroller, 3)", dashboardCode);
        Assert.Contains("var pickerOnTopBar = gameScopedWorkspace", dashboardCode);
        Assert.Contains("GameSwitcherHost.Visibility = gameScopedWorkspace", dashboardCode);
        Assert.Contains("x:Name=\"GameBrowserScrim\"", dashboard);
        Assert.Contains("Style=\"{StaticResource GscRedesignFloatingPickerCard}\"", dashboard);
        Assert.Contains("MouseLeftButtonDown=\"OnGameBrowserScrimMouseDown\"", dashboard);
        Assert.Contains("Text=\"{Binding Initials}\"", dashboard);
        Assert.Contains("Text=\"{Binding MetaDisplay}\"", dashboard);
        Assert.Contains("x:Name=\"HealthPill\"", dashboard);
        Assert.Contains("Binding=\"{Binding GamePicker.FilteredCount}\"", dashboard);
        Assert.Contains("Value=\"LudusaviUnavailable\"", dashboard);
        Assert.Contains("an in-host floating layer clipped by the Playnite page", dashboardCode);
        Assert.Contains("GameBrowserScrim.Visibility = gameBrowserVisibility", dashboardCode);
        Assert.Contains("GameBrowserPanel.Width = layout.IsCompactGameBrowser ? double.NaN : floatingPickerWidth", dashboardCode);
    }

    [Fact]
    public void SaveHistoryInspectorDoesNotShowDisabledControlsOrUnlabelledPillsWithoutASelection()
    {
        var repositoryRoot = FindRepositoryRoot();
        var saves = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "SaveCenterView.xaml"));

        Assert.Contains("x:Name=\"SaveHistoryActionsScrollViewer\"", saves);
        Assert.Contains("SelectedBackup", saves);
        Assert.Contains("Command=\"{Binding RestoreCommand}\"", saves);
        Assert.Contains("Command=\"{Binding UndoRestoreCommand}\"", saves);
        Assert.Contains("Text=\"{Binding BackupComment", saves);
        Assert.DoesNotContain("SaveHistoryInspectorTabs", saves);
    }

    [Fact]
    public void SettingsRedesignMovesCategoriesWithoutRemovingExistingFieldsOrSaveSemantics()
    {
        var repositoryRoot = FindRepositoryRoot();
        var settings = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Settings", "GameSaveCenterSettingsView.xaml"));
        var settingsCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Settings", "GameSaveCenterSettingsView.xaml.cs"));
        var renderHarness = File.ReadAllText(Path.Combine(repositoryRoot, "tests", "GameSaveCenter.RenderHarness", "Program.cs"));

        Assert.Contains("x:Name=\"SettingsSectionTabs\"", settings);
        Assert.Contains("x:Name=\"SettingsWorkspace\"", settings);
        Assert.Contains("x:Name=\"SettingsCategoryRail\"", settings);
        Assert.Contains("Style=\"{StaticResource GscSettingsSectionTabs}\"", settings);
        Assert.Contains("SelectionChanged=\"OnSettingsTabSelectionChanged\"", settings);
        Assert.Contains("x:Name=\"SettingsScroller\"", settings);
        Assert.Contains("x:Name=\"SettingsHeader\" Style=\"{DynamicResource GscRedesignWorkspaceHeroCard}\"", settings);
        Assert.Contains("Style=\"{DynamicResource GscRedesignHeroEyebrow}\"", settings);
        Assert.Contains("Content=\"常规与目录\"", settings);
        Assert.Contains("Content=\"备份与恢复\"", settings);
        Assert.Contains("Content=\"外观与可访问性\"", settings);
        Assert.Contains("Content=\"自动化与媒体\"", settings);
        Assert.Contains("已保存 · 由 Playnite 保存按钮提交", settings);
        Assert.Contains("ToolTip=\"设置仍由 Playnite 设置窗口的保存和取消按钮提交。\"", settings);
        Assert.Contains("x:Name=\"SettingsHeaderGrid\"", settings);
        Assert.Contains("x:Name=\"SettingsHeaderHintRow\" Height=\"0\"", settings);
        Assert.Contains("Text=\"{Binding WorkerExecutable, UpdateSourceTrigger=PropertyChanged}\"", settings);
        Assert.Contains("SelectedValue=\"{Binding BackupFormat, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged, TargetNullValue={x:Static contracts:BackupStorageFormat.Zip}, FallbackValue={x:Static contracts:BackupStorageFormat.Zip}}\"", settings);
        Assert.Contains("SelectedValue=\"{Binding Compression, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged, TargetNullValue=zstd, FallbackValue=zstd}\"", settings);
        Assert.Contains("SelectedValue=\"{Binding ThemeMode, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged}\"", settings);
        Assert.Contains("x:Name=\"ThemeModeSelector\"", settings);
        Assert.Contains("SelectionChanged=\"OnThemeModeChanged\"", settings);
        Assert.Contains("IsChecked=\"{Binding EnableUiAnimations}\"", settings);
        Assert.Contains("IsChecked=\"{Binding EnableCloudUpload}\"", settings);
        Assert.Contains("Click=\"OnExportSettingsClick\"", settings);
        Assert.Contains("Click=\"OnImportSettingsClick\"", settings);
        Assert.Contains("SettingsHeaderHintRow.Height = stackHeaderHint ? GridLength.Auto : new GridLength(0)", settingsCode);
        Assert.Contains("Grid.SetColumnSpan(SettingsSaveHint, stackHeaderHint ? 2 : 1)", settingsCode);
        Assert.Contains("SettingsSaveHint.Margin = stackHeaderHint", settingsCode);
        Assert.Contains("SettingsShell.HorizontalAlignment = HorizontalAlignment.Stretch", settingsCode);
        Assert.Contains("if (view is GameSaveCenterSettingsView settings)", renderHarness);
        Assert.Contains("settings.ApplyThemeForAudit(mode)", renderHarness);
        Assert.Contains("SettingsShell.MaxWidth = 1360", settingsCode);
        Assert.Contains("Grid.SetColumnSpan(SettingsCategoryRail, 3)", settingsCode);
        Assert.Contains("Grid.SetRow(SettingsScroller, 1)", settingsCode);
        Assert.Contains("SettingsCompactContentRow.Height = new GridLength(1, GridUnitType.Star)", settingsCode);
        Assert.Contains("x:Name=\"SettingsDemoShell\" Style=\"{StaticResource GscShellStyle}\"", settings);
        Assert.Contains("MaxWidth=\"1360\" HorizontalAlignment=\"Stretch\"", settings);
        var redesign = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "Redesign.xaml"));
        Assert.Contains("DockPanel.Dock=\"Left\"", redesign);
        Assert.DoesNotContain("DockPanel.Dock=\"{TemplateBinding TabStripPlacement}\"", redesign);
    }

    [Fact]
    public void ProductionXamlUsesOnlyRealDockEnumValues()
    {
        var repositoryRoot = FindRepositoryRoot();
        var productionRoot = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite");
        var invalid = Directory.EnumerateFiles(productionRoot, "*.xaml", SearchOption.AllDirectories)
            .SelectMany(path => Regex.Matches(File.ReadAllText(path), "DockPanel\\.Dock=\\\"([^\\\"]+)\\\"")
                .Cast<Match>()
                .Select(match => (Path.GetFileName(path), match.Groups[1].Value)))
            .Where(item => !item.Item2.StartsWith("{")
                && item.Item2 is not ("Top" or "Bottom" or "Left" or "Right"))
            .ToList();

        Assert.Empty(invalid);
    }

    [Fact]
    public void DashboardKeepsDemoFooterHierarchyWithoutReintroducingStatusBarLayout()
    {
        var repositoryRoot = FindRepositoryRoot();
        var dashboard = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml"));

        Assert.Contains("x:Name=\"DemoFooter\" Grid.Row=\"3\"", dashboard);
        Assert.Contains("x:Name=\"DemoFooterNote\"", dashboard);
        Assert.Contains("x:Name=\"DemoFooterHint\"", dashboard);
        Assert.Contains("TextTrimming=\"CharacterEllipsis\"", dashboard);
        Assert.Contains("x:Name=\"StatusPill\" Visibility=\"Collapsed\"", dashboard);
    }

    [Fact]
    public void SharedSectionCardMatchesDemoReadingSurfaceGeometry()
    {
        var repositoryRoot = FindRepositoryRoot();
        var redesign = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "Redesign.xaml"));
        var sectionStart = redesign.IndexOf("x:Key=\"GscRedesignSectionCard\"", StringComparison.Ordinal);
        Assert.True(sectionStart >= 0);
        var sectionEnd = redesign.IndexOf("<Style x:Key=", sectionStart + 1, StringComparison.Ordinal);
        Assert.True(sectionEnd > sectionStart);
        var section = redesign.Substring(sectionStart, sectionEnd - sectionStart);

        Assert.Contains("CornerRadius\" Value=\"{StaticResource GscGeometryCornerCard}\"", section);
        Assert.Contains("RoundedClipBehavior.ClipToRoundedCorners\" Value=\"True\"", section);
        Assert.Contains("Padding\" Value=\"16\"", section);
        Assert.Contains("ClipToBounds\" Value=\"True\"", section);
        Assert.Contains("Effect\" Value=\"{x:Null}\"", section);
    }

    [Fact]
    public void TaskSearchTextKeepsVisibleViewportAtExistingFieldHeight()
    {
        Exception? exception = null;
        double textBoxHeight = 0;
        double contentViewportHeight = 0;
        double contentExtentHeight = 0;
        Brush? contentForeground = null;

        var thread = new Thread(() =>
        {
            try
            {
                var resources = (ResourceDictionary)XamlReader.Parse(@"
<ResourceDictionary xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
                    xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"">
    <ResourceDictionary.MergedDictionaries>
        <ResourceDictionary Source=""/GameSaveCenter.Playnite;component/Themes/DesignTokens.xaml""/>
        <ResourceDictionary Source=""/GameSaveCenter.Playnite;component/Themes/WpfUiProduction.xaml""/>
    </ResourceDictionary.MergedDictionaries>
</ResourceDictionary>");

                var textBox = new TextBox
                {
                    Style = Assert.IsType<Style>(resources["GscWpfUiTextBox"]),
                    Width = 320,
                    Text = "测试任务",
                    Padding = new Thickness(30, 7, 38, 7)
                };
                var host = new Border
                {
                    Width = 420,
                    Height = 80,
                    Resources = resources,
                    Child = textBox
                };
                host.Measure(new Size(420, 80));
                host.Arrange(new Rect(0, 0, 420, 80));
                host.UpdateLayout();

                textBoxHeight = textBox.ActualHeight;
                textBox.ApplyTemplate();
                if (textBox.Template.FindName("PART_ContentHost", textBox) is ScrollViewer contentHost)
                {
                    contentViewportHeight = contentHost.ViewportHeight;
                    contentExtentHeight = contentHost.ExtentHeight;
                    contentForeground = TextElement.GetForeground(contentHost);
                }
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
        Assert.True(textBoxHeight >= 36,
            $"Task search text box should keep its baseline minimum while allowing natural growth: height={textBoxHeight}");
        Assert.True(contentViewportHeight >= contentExtentHeight,
            $"Task search text is vertically clipped: viewport={contentViewportHeight}, extent={contentExtentHeight}");
        Assert.NotNull(contentForeground);
        Assert.NotEqual(Colors.Transparent, ((SolidColorBrush)contentForeground!).Color);
    }

    [Fact]
    public void SharedActionAndFilterStylesKeepButtonAlignmentAndVisibleAllDefault()
    {
        Exception? exception = null;
        double actionMinHeight = 0;
        double compactMinHeight = 0;
        double textBoxMinHeight = 0;
        double comboBoxMinHeight = 0;
        double textBoxContentViewportHeight = 0;
        double textBoxContentExtentHeight = 0;
        HorizontalAlignment actionHorizontalAlignment = HorizontalAlignment.Left;
        VerticalAlignment actionVerticalAlignment = VerticalAlignment.Top;
        int filterSelectedIndex = -1;
        object? filterSelectedItem = null;

        var thread = new Thread(() =>
        {
            try
            {
                var resources = (ResourceDictionary)XamlReader.Parse(@"
<ResourceDictionary xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
                    xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"">
    <ResourceDictionary.MergedDictionaries>
        <ResourceDictionary Source=""/GameSaveCenter.Playnite;component/Themes/DesignTokens.xaml""/>
        <ResourceDictionary Source=""/GameSaveCenter.Playnite;component/Themes/WpfUiProduction.xaml""/>
        <ResourceDictionary Source=""/GameSaveCenter.Playnite;component/Themes/Redesign.xaml""/>
    </ResourceDictionary.MergedDictionaries>
</ResourceDictionary>");

                var host = new UserControl { Resources = resources };
                var panel = new StackPanel();
                var action = new GameSaveCenter.Playnite.Controls.Button
                {
                    Style = Assert.IsType<Style>(resources["GscWpfUiPrimaryButton"]),
                    Content = "测试操作"
                };
                var filter = new ComboBox
                {
                    Style = Assert.IsType<Style>(resources["GscWpfUiFilterComboBox"]),
                    ItemsSource = new[] { "全部", "失败" }
                };
                var textBox = new TextBox
                {
                    Style = Assert.IsType<Style>(resources["GscWpfUiTextBox"]),
                    Text = @"C:\Users\lopmatu\AppData\Roaming\Playnite\Extensions\GameSaveCenter\GameSaveCenter.Playnite.dll"
                };
                var compact = new GameSaveCenter.Playnite.Controls.Button
                {
                    Style = Assert.IsType<Style>(resources["GscWpfUiCompactButton"]),
                    Content = "紧凑操作"
                };
                panel.Children.Add(action);
                panel.Children.Add(compact);
                panel.Children.Add(filter);
                panel.Children.Add(textBox);
                host.Content = panel;
                host.Measure(new Size(420, 120));
                host.Arrange(new Rect(0, 0, 420, 120));
                host.UpdateLayout();
                actionMinHeight = action.MinHeight;
                compactMinHeight = compact.MinHeight;
                textBoxMinHeight = textBox.MinHeight;
                comboBoxMinHeight = filter.MinHeight;
                actionHorizontalAlignment = action.HorizontalContentAlignment;
                actionVerticalAlignment = action.VerticalContentAlignment;
                filterSelectedIndex = filter.SelectedIndex;
                filterSelectedItem = filter.SelectedItem;
                textBox.ApplyTemplate();
                if (textBox.Template.FindName("PART_ContentHost", textBox) is ScrollViewer contentHost)
                {
                    textBoxContentViewportHeight = contentHost.ViewportHeight;
                    textBoxContentExtentHeight = contentHost.ExtentHeight;
                }
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
        Assert.Equal(HorizontalAlignment.Center, actionHorizontalAlignment);
        Assert.Equal(VerticalAlignment.Center, actionVerticalAlignment);
        Assert.Equal(36, actionMinHeight);
        Assert.Equal(30, compactMinHeight);
        Assert.Equal(actionMinHeight, textBoxMinHeight);
        Assert.Equal(actionMinHeight, comboBoxMinHeight);
        Assert.Equal(0, filterSelectedIndex);
        Assert.Equal("全部", filterSelectedItem);
        Assert.True(textBoxContentViewportHeight >= textBoxContentExtentHeight,
            $"TextBox content host is vertically clipped: viewport={textBoxContentViewportHeight}, extent={textBoxContentExtentHeight}");

        var repositoryRoot = FindRepositoryRoot();
        var tokens = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "DesignTokens.xaml"));
        var production = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "WpfUiProduction.xaml"));
        var redesign = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Themes", "Redesign.xaml"));
        var settings = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Settings", "GameSaveCenterSettingsView.xaml"));
        var dashboard = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml"));
        var trainer = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "TrainerCenterView.xaml"));
        var trainerCode = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "TrainerCenterView.xaml.cs"));
        var media = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MediaCenterView.xaml"));
        var maintenance = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "MaintenanceView.xaml"));
        var tasks = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "TaskCenterView.xaml"));
        var overview = File.ReadAllText(Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views", "OverviewView.xaml"));

        Assert.Contains("x:Key=\"GscButtonHeight\">36", tokens);
        Assert.Contains("x:Key=\"GscCompactButtonHeight\">30", tokens);
        Assert.Contains("<Style x:Key=\"GscButtonBase\"", tokens);
        Assert.Contains("<Setter Property=\"MinHeight\" Value=\"{DynamicResource GscButtonHeight}\"/>", tokens);
        Assert.Contains("<Setter Property=\"MinHeight\" Value=\"{DynamicResource GscButtonHeight}\"/>", production);
        Assert.Contains("<Style x:Key=\"GscWpfUiCompactButton\"", production);
        Assert.Contains("<Setter Property=\"MinHeight\" Value=\"{DynamicResource GscCompactButtonHeight}\"/>", production);
        Assert.DoesNotContain("<Setter Property=\"Height\" Value=\"{DynamicResource GscButtonHeight}\"/>", production);
        Assert.Contains("<ControlTemplate x:Key=\"GscWpfUiTextBoxTemplate\"", production);
        Assert.Contains("TextElement.Foreground=\"{TemplateBinding Foreground}\"", production);
        Assert.Contains("TextElement.FontFamily=\"{TemplateBinding FontFamily}\"", production);
        Assert.Contains("TextElement.FontSize=\"{TemplateBinding FontSize}\"", production);
        Assert.Contains("Padding=\"0\"", production);
        Assert.Contains("Margin=\"0\"", production);
        var productionTextBoxTemplateStart = production.IndexOf("x:Key=\"GscWpfUiTextBoxTemplate\"", StringComparison.Ordinal);
        var productionComboBoxTemplateStart = production.IndexOf("x:Key=\"GscWpfUiComboBoxTemplate\"", productionTextBoxTemplateStart, StringComparison.Ordinal);
        Assert.True(productionTextBoxTemplateStart >= 0 && productionComboBoxTemplateStart > productionTextBoxTemplateStart);
        var productionTextBoxTemplate = production.Substring(productionTextBoxTemplateStart, productionComboBoxTemplateStart - productionTextBoxTemplateStart);
        Assert.DoesNotContain("Padding=\"{TemplateBinding Padding}\"", productionTextBoxTemplate);
        Assert.DoesNotContain("Margin=\"{TemplateBinding Padding}\"", productionTextBoxTemplate);
        Assert.Contains("VerticalAlignment=\"Stretch\"", production);
        Assert.Contains("<Setter Property=\"VerticalContentAlignment\" Value=\"Center\"/>", production);
        Assert.Contains("<Setter Property=\"HorizontalScrollBarVisibility\" Value=\"Hidden\"/>", production);
        Assert.DoesNotContain("HorizontalScrollBarVisibility=\"Auto\"", settings);
        Assert.Contains("<Setter Property=\"MinHeight\" Value=\"{DynamicResource GscButtonHeight}\"/>", redesign);
        Assert.Contains("<Setter Property=\"HorizontalContentAlignment\" Value=\"Center\"/>", redesign);
        Assert.Contains("<Setter Property=\"VerticalContentAlignment\" Value=\"Center\"/>", redesign);
        Assert.DoesNotContain("<Style x:Key=\"GscButtonBase\"", dashboard);
        Assert.DoesNotContain("<Style x:Key=\"GscPrimaryButton\"", dashboard);
        Assert.Contains("Style=\"{StaticResource GscButtonBase}\"", dashboard);
        Assert.Contains("Style=\"{StaticResource GscPrimaryButton}\"", dashboard);
        Assert.DoesNotContain("MinHeight=\"38\"", trainer);
        Assert.Contains("x:Name=\"TrainerSearchTextBox\"", trainer);
        Assert.Contains("x:Name=\"TrainerImportEntryComboBox\"", trainer);
        Assert.Contains("var searchWidth = Math.Max(260, Math.Min(680", trainerCode);
        Assert.Contains("var importWidth = Math.Max(240, Math.Min(520", trainerCode);
        Assert.Contains("x:Key=\"GscWpfUiFilterComboBox\"", production);
        Assert.Contains("<Setter Property=\"SelectedIndex\" Value=\"0\"/>", production);
        Assert.Contains("MinHeight\" Value=\"{DynamicResource GscButtonHeight}\"", redesign);
        Assert.Contains("Style=\"{StaticResource GscWpfUiPickerFilterComboBox}\" ItemsSource=\"{Binding GamePicker.PlatformFilterOptions}\"", dashboard);
        Assert.Contains("GamePicker.StatusFilter, Mode=OneWay", dashboard);
        Assert.Contains("GamePicker.SortMode, Mode=OneWay", dashboard);
        Assert.Contains("Style=\"{DynamicResource GscWpfUiFilterComboBox}\" ItemsSource=\"{Binding MediaFilterOptions}\" SelectedItem=\"{Binding MediaFilter, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged, TargetNullValue=全部, FallbackValue=全部}\"", media);
        Assert.Contains("SelectedItem=\"{Binding MediaFilter, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged, TargetNullValue=全部, FallbackValue=全部}\"", media);
        Assert.Contains("x:Name=\"MediaSummaryPanel\" Grid.Row=\"0\" Style=\"{DynamicResource GscRedesignSectionCard}\"", media);
        Assert.DoesNotContain("GscRedesignMetricBorder", media);
        Assert.Equal(9, Regex.Matches(tasks, "Style=\"\\{DynamicResource GscWpfUiFilterComboBox\\}\"").Count);
        Assert.Contains("TaskStatusFilter, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged, TargetNullValue=全部, FallbackValue=全部", tasks);
        Assert.Contains("TaskGameFilter, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged, TargetNullValue=全部, FallbackValue=全部", tasks);
        Assert.Contains("TaskTypeFilter, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged, TargetNullValue=全部, FallbackValue=全部", tasks);
        Assert.Contains("TaskHistoryScope, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged", tasks);
        Assert.Contains("TaskHistoryRange, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged", tasks);
        Assert.Contains("TaskFilterPresets", tasks);
        Assert.Contains("Style=\"{DynamicResource GscWpfUiComboBox}\" ItemsSource=\"{Binding DeviceDecisionOptions}\" SelectedItem=\"{Binding DeviceDecision, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged, TargetNullValue=稍后处理, FallbackValue=稍后处理}\"", maintenance);
        Assert.Contains("<Setter Property=\"VerticalContentAlignment\" Value=\"Stretch\"/>", overview);
        Assert.DoesNotContain("ScrollViewer.VerticalContentAlignment\" Value=\"Center\"", overview);

        // ComboBox selection text follows the same content-alignment and foreground
        // contract as shared buttons. The selected display is a direct ComboBox
        // template child so these bindings do not depend on the nested ToggleButton tree.
        var productionComboBoxTemplateEnd = production.IndexOf("<!-- Implicit item styling", productionComboBoxTemplateStart, StringComparison.Ordinal);
        Assert.True(productionComboBoxTemplateEnd > productionComboBoxTemplateStart);
        var productionComboBoxTemplate = production.Substring(productionComboBoxTemplateStart, productionComboBoxTemplateEnd - productionComboBoxTemplateStart);
        Assert.Contains("x:Name=\"SelectedItemContent\"", productionComboBoxTemplate);
        Assert.Contains("x:Name=\"DisplayMemberText\"", productionComboBoxTemplate);
        Assert.Contains("Content=\"{Binding SelectionBoxItem, RelativeSource={RelativeSource TemplatedParent}}\"", productionComboBoxTemplate);
        Assert.Contains("Text=\"{Binding Text, RelativeSource={RelativeSource TemplatedParent}}\"", productionComboBoxTemplate);
        Assert.Contains("x:Name=\"SelectedItemContent\"\n                                  Visibility=\"Visible\"", productionComboBoxTemplate);
        Assert.Contains("x:Name=\"DisplayMemberText\"\n                           Grid.Column=\"0\"\n                           Visibility=\"Collapsed\"", productionComboBoxTemplate);
        Assert.Contains("VerticalAlignment=\"{Binding VerticalContentAlignment, RelativeSource={RelativeSource TemplatedParent}}\"", productionComboBoxTemplate);
        Assert.Contains("TextElement.Foreground=\"{Binding Foreground, RelativeSource={RelativeSource TemplatedParent}}\"", productionComboBoxTemplate);
        Assert.Contains("TextElement.FontFamily=\"{Binding FontFamily, RelativeSource={RelativeSource TemplatedParent}}\"", productionComboBoxTemplate);
        Assert.Contains("TextElement.FontSize=\"{Binding FontSize, RelativeSource={RelativeSource TemplatedParent}}\"", productionComboBoxTemplate);
        Assert.Contains("TextElement.FontWeight=\"{Binding FontWeight, RelativeSource={RelativeSource TemplatedParent}}\"", productionComboBoxTemplate);
        Assert.Contains("<Setter Property=\"HorizontalContentAlignment\" Value=\"Left\"/>", production);
        Assert.Contains("TextElement.Foreground=\"{TemplateBinding Foreground}\"", production);
        Assert.Contains("HorizontalAlignment=\"{Binding HorizontalContentAlignment, RelativeSource={RelativeSource AncestorType=ComboBox}}\"", tokens);
        Assert.Contains("VerticalAlignment=\"{Binding VerticalContentAlignment, RelativeSource={RelativeSource AncestorType=ComboBox}}\"", tokens);
        Assert.Contains("TextElement.Foreground=\"{Binding Foreground, RelativeSource={RelativeSource AncestorType=ComboBox}}\"", tokens);
        Assert.Contains("TextElement.Foreground=\"{TemplateBinding Foreground}\"", tokens);
    }

    [Fact]
    public void ExtractedWorkspacesUseTheSharedDemoLayoutWithoutReplacingTheirRealContent()
    {
        var repositoryRoot = FindRepositoryRoot();
        var viewsRoot = Path.Combine(repositoryRoot, "src", "GameSaveCenter.Playnite", "Views");
        var workspaceViews = new[]
        {
            "SaveCenterView.xaml",
            "TrainerCenterView.xaml",
            "MediaCenterView.xaml",
            "TaskCenterView.xaml",
            "MaintenanceView.xaml"
        };

        foreach (var view in workspaceViews)
        {
            var xaml = File.ReadAllText(Path.Combine(viewsRoot, view));
            // All workspaces now use the demo's compact page rhythm. Game-scoped pages
            // receive their only game context from Dashboard; global pages start directly
            // with summary cards instead of spending a permanent row on a redundant hero.
            if (view != "TaskCenterView.xaml")
            {
                Assert.True(
                    xaml.IndexOf("BasedOn=\"{StaticResource GscRedesignWorkspaceTabControl}\"", StringComparison.Ordinal) >= 0
                    || xaml.IndexOf("Style=\"{StaticResource GscRedesignWorkspaceTabControl}\"", StringComparison.Ordinal) >= 0,
                    $"{view} must use the shared Demo workspace TabControl style directly or through a local extension.");
            }
            Assert.DoesNotContain("GscRedesignWorkspaceHeroCard", xaml);
            Assert.DoesNotContain("WorkspaceHero", xaml);
        }

        Assert.Contains("ItemsSource=\"{Binding Backups}\"", File.ReadAllText(Path.Combine(viewsRoot, "SaveCenterView.xaml")));
        Assert.Contains("ItemsSource=\"{Binding GameTools}\"", File.ReadAllText(Path.Combine(viewsRoot, "TrainerCenterView.xaml")));
        Assert.Contains("ItemsSource=\"{Binding MediaView}\"", File.ReadAllText(Path.Combine(viewsRoot, "MediaCenterView.xaml")));
        Assert.Contains("ItemsSource=\"{Binding TasksView}\"", File.ReadAllText(Path.Combine(viewsRoot, "TaskCenterView.xaml")));
        Assert.Contains("ItemsSource=\"{Binding Findings}\"", File.ReadAllText(Path.Combine(viewsRoot, "MaintenanceView.xaml")));

        var saveCenter = File.ReadAllText(Path.Combine(viewsRoot, "SaveCenterView.xaml"));
        var mediaCenter = File.ReadAllText(Path.Combine(viewsRoot, "MediaCenterView.xaml"));
        var maintenance = File.ReadAllText(Path.Combine(viewsRoot, "MaintenanceView.xaml"));

        Assert.Contains("Style=\"{DynamicResource GscRedesignSubCard}\"", saveCenter);
        Assert.Contains("Style=\"{DynamicResource GscRedesignInfoBand}\"", mediaCenter);
        Assert.Contains("Style=\"{DynamicResource GscRedesignCounterPill}\"", mediaCenter);
        Assert.Contains("SelectionMode=\"Extended\"", mediaCenter);
        Assert.Contains("VirtualizingPanel.VirtualizationMode=\"Recycling\"", mediaCenter);
        Assert.Contains("Style=\"{DynamicResource GscRedesignSubCard}\"", maintenance);
        Assert.Contains("Command=\"{Binding RestoreCommand}\"", saveCenter);
        Assert.Contains("Command=\"{Binding SaveDeviceDecisionCommand}\"", maintenance);
        Assert.Contains("Command=\"{Binding RestoreStagedRemoteBackupCommand}\"", maintenance);
    }

    [Fact]
    public void GameContextButtonKeepsCompositeGridContentThroughItsRuntimeTemplate()
    {
        Exception? exception = null;

        var thread = new Thread(() =>
        {
            try
            {
                var resources = (ResourceDictionary)XamlReader.Parse(@"
<ResourceDictionary xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
                    xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"">
    <ResourceDictionary.MergedDictionaries>
        <ResourceDictionary Source=""/GameSaveCenter.Playnite;component/Themes/DesignTokens.xaml""/>
        <ResourceDictionary Source=""/GameSaveCenter.Playnite;component/Themes/WpfUiProduction.xaml""/>
        <ResourceDictionary Source=""/GameSaveCenter.Playnite;component/Themes/Redesign.xaml""/>
    </ResourceDictionary.MergedDictionaries>
</ResourceDictionary>");
                var content = new Grid();
                content.Children.Add(new TextBlock { Text = "游戏" });
                var button = new System.Windows.Controls.Button
                {
                    Style = (Style)resources["GscRedesignGameContextButton"],
                    Content = content,
                    Width = 320,
                    Height = 54
                };
                var host = new Grid { Width = 320, Height = 54, Resources = resources };
                host.Children.Add(button);
                host.Measure(new Size(320, 54));
                host.Arrange(new Rect(0, 0, 320, 54));
                button.ApplyTemplate();

                Assert.Null(button.ContentTemplate);
                var chrome = Assert.IsType<Border>(button.Template.FindName("Chrome", button));
                Assert.Equal(1, VisualTreeHelper.GetChildrenCount(chrome));
                var presenter = Assert.IsType<ContentPresenter>(VisualTreeHelper.GetChild(chrome, 0));
                Assert.Same(content, presenter.Content);
                Assert.IsType<Grid>(presenter.Content);
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
    }

    [Fact]
    public void FinalRedesignResourceDictionaryParsesInsideThePluginScope()
    {
        Exception? exception = null;

        var thread = new Thread(() =>
        {
            try
            {
                var resources = (ResourceDictionary)XamlReader.Parse(@"
<ResourceDictionary xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
                    xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"">
    <ResourceDictionary.MergedDictionaries>
        <ResourceDictionary Source=""/GameSaveCenter.Playnite;component/Themes/DesignTokens.xaml""/>
        <ResourceDictionary Source=""/GameSaveCenter.Playnite;component/Themes/WpfUiProduction.xaml""/>
        <ResourceDictionary Source=""/GameSaveCenter.Playnite;component/Themes/Redesign.xaml""/>
    </ResourceDictionary.MergedDictionaries>
</ResourceDictionary>");

                Assert.IsType<Style>(resources["GscRedesignSectionCard"]);
                Assert.IsType<Style>(resources["GscRedesignWorkspaceHeroCard"]);
                Assert.IsType<Style>(resources["GscRedesignHeroEyebrow"]);
                Assert.IsType<Style>(resources["GscRedesignHeroTitle"]);
                Assert.IsType<Style>(resources["GscRedesignInfoBand"]);
                Assert.IsType<Style>(resources["GscDiagnosticHintBubble"]);
                Assert.IsType<Style>(resources["GscDiagnosticHintText"]);
                Assert.IsType<Style>(resources["GscRedesignSubCard"]);
                Assert.IsType<Style>(resources["GscRedesignCounterPill"]);
                Assert.IsType<Style>(resources["GscRedesignSettingsTabControl"]);
                Assert.IsType<Style>(resources["GscRedesignSettingsTabItem"]);
                Assert.IsType<Style>(resources["GscInternalTabControl"]);
                Assert.IsType<Style>(resources["GscInternalTabItem"]);
                Assert.IsType<Style>(resources["GscToolbarActionRow"]);
                Assert.IsType<Style>(resources["GscToolbarOverflowButton"]);
            }
            catch (Exception caught)
            {
                exception = caught;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(exception);
    }

    private static string FindRepositoryRoot()
        => TestRepositoryContext.Root;
}
