using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml;
using System.Xml.Linq;
using GameSaveCenter.Playnite.Controls;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

public sealed class R09IconSemanticBehaviorTests
{
    private static readonly IReadOnlyDictionary<string, string> SemanticIcons =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["备份"] = "GscIconActionBackup",
            ["恢复"] = "GscIconActionRestore",
            ["上传"] = "GscIconActionUpload",
            ["校验"] = "GscIconActionVerify",
            ["归类"] = "GscIconActionCategorize",
            ["忽略"] = "GscIconActionIgnore"
        };

    [Theory]
    [InlineData(16)]
    [InlineData(24)]
    [InlineData(32)]
    public void StandaloneIconKeepsArrowAndBothGripsVisibleOnItsOwnTile(int size)
    {
        RunSta(() =>
        {
            var path = Path.Combine(TestRepositoryContext.Root, "src", "GameSaveCenter.Playnite", "icon.png");
            using var stream = File.OpenRead(path);
            var icon = new BitmapImage();
            icon.BeginInit();
            icon.CacheOption = BitmapCacheOption.OnLoad;
            icon.StreamSource = stream;
            icon.DecodePixelWidth = size;
            icon.EndInit();
            Assert.Equal(size, icon.PixelHeight);

            var bitmap = new FormatConvertedBitmap(icon, PixelFormats.Bgra32, null, 0);
            var pixels = new uint[size * size];
            bitmap.CopyPixels(pixels, size * 4, 0);
            Assert.Equal(0u, pixels[0] >> 24);
            // The extension manager can draw the PNG over either theme, without a GlyphBrush.
            var tile = pixels[size + size / 2];
            Assert.Equal(255u, tile >> 24);
            int Brightness(uint pixel) => (int)((pixel & 255) + ((pixel >> 8) & 255) + ((pixel >> 16) & 255));
            bool HasStroke(int left, int top, int right, int bottom) =>
                Enumerable.Range(top, bottom - top).Any(y =>
                    Enumerable.Range(left, right - left).Any(x =>
                        Brightness(pixels[y * size + x]) > Brightness(tile) + 200));
            Assert.True(HasStroke(size / 3, 0, 2 * size / 3, size / 2));
            Assert.True(HasStroke(0, 2 * size / 3, size / 3, size));
            Assert.True(HasStroke(2 * size / 3, 2 * size / 3, size, size));
        });
    }

    [Fact]
    public void SemanticActionIconsAreNonEmptyVectorsWithOneSharedCompactSize()
    {
        RunSta(() =>
        {
            var resources = LoadIconPack();
            var style = Assert.IsType<Style>(resources["GscActionIcon"]);
            Assert.Equal(18d, SetterValue<double>(style, FrameworkElement.WidthProperty));
            Assert.Equal(18d, SetterValue<double>(style, FrameworkElement.HeightProperty));
            Assert.Equal(new Thickness(0, 0, 4, 0), SetterValue<Thickness>(style, FrameworkElement.MarginProperty));

            foreach (var pair in SemanticIcons)
            {
                var geometry = Assert.IsAssignableFrom<Geometry>(resources[pair.Value]);
                Assert.False(geometry.IsEmpty(), $"{pair.Key} icon has an empty geometry.");
                Assert.True(geometry.Bounds.Width > 0 && geometry.Bounds.Height > 0,
                    $"{pair.Key} icon has no measurable bounds.");
            }
        });
    }

    [Fact]
    public void ProductionActionUsagesShareTheSemanticMapAndDisabledButtonsKeepTheirVector()
    {
        var root = TestRepositoryContext.Root;
        var usages = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["src/GameSaveCenter.Playnite/Views/DashboardView.xaml"] = new[] { "备份", "校验" },
            ["src/GameSaveCenter.Playnite/Views/SaveCenterView.xaml"] = new[] { "备份", "恢复", "校验" },
            ["src/GameSaveCenter.Playnite/Views/MaintenanceView.xaml"] = new[] { "上传", "校验" },
            ["src/GameSaveCenter.Playnite/Views/MediaCenterView.xaml"] = new[] { "归类", "忽略", "恢复" }
        };

        foreach (var usage in usages)
        {
            var document = XDocument.Load(Path.Combine(root, usage.Key));
            var iconAttributes = document
                .Descendants()
                .Where(element => element.Name.LocalName == "ThemeAwareIcon")
                .Select(element => (string?)element.Attribute("IconData"))
                .Where(value => value != null)
                .ToArray();

            foreach (var semantic in usage.Value)
            {
                Assert.Contains($"{{StaticResource {SemanticIcons[semantic]}}}", iconAttributes);
            }
        }

        RunSta(() =>
        {
            var resources = LoadIconPack();
            foreach (var iconKey in SemanticIcons.Values)
            {
                var geometry = Assert.IsAssignableFrom<Geometry>(resources[iconKey]);
                var icon = new ThemeAwareIcon
                {
                    IconData = geometry,
                    Style = Assert.IsType<Style>(resources["GscActionIcon"])
                };
                var button = new System.Windows.Controls.Button { Content = icon, IsEnabled = false };
                button.Foreground = SystemColors.GrayTextBrush;
                var window = new Window
                {
                    Content = button,
                    Width = 80,
                    Height = 60,
                    ShowInTaskbar = false,
                    WindowStyle = WindowStyle.None,
                    Opacity = 0.01
                };

                try
                {
                    window.Show();
                    window.UpdateLayout();
                    Assert.Same(geometry, icon.IconData);
                    Assert.Equal(Visibility.Visible, icon.Visibility);
                    Assert.Equal(18d, icon.ActualWidth, 0.1d);
                    Assert.Equal(18d, icon.ActualHeight, 0.1d);
                    Assert.Same(button.Foreground, icon.Foreground);
                    button.IsEnabled = true;
                    foreach (var brush in new[] { Brushes.White, Brushes.Black, SystemColors.HighlightTextBrush })
                    {
                        button.Foreground = brush;
                        window.UpdateLayout();
                        Assert.Same(button.Foreground, icon.Foreground);
                    }
                }
                finally
                {
                    window.Close();
                }
            }
        });
    }

    private static ResourceDictionary LoadIconPack()
    {
        var path = Path.Combine(
            TestRepositoryContext.Root,
            "src",
            "GameSaveCenter.Playnite",
            "Themes",
            "GscIconPack.xaml");
        var markup = File.ReadAllText(path).Replace(
            "clr-namespace:GameSaveCenter.Playnite.Controls",
            "clr-namespace:GameSaveCenter.Playnite.Controls;assembly=GameSaveCenter.Playnite");
        return Assert.IsType<ResourceDictionary>(XamlReader.Parse(markup));
    }

    private static T SetterValue<T>(Style style, DependencyProperty property)
    {
        var setter = style.Setters
            .OfType<Setter>()
            .Single(item => item.Property == property);
        return Assert.IsType<T>(setter.Value);
    }

    private static void RunSta(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
                System.Windows.Threading.Dispatcher.CurrentDispatcher.InvokeShutdown();
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(failure);
    }
}
