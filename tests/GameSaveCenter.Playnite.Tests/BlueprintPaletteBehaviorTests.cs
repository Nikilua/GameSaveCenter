using System;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using GameSaveCenter.Playnite.Infrastructure;
using GameSaveCenter.Playnite.Views;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

public sealed class BlueprintPaletteBehaviorTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BlueprintTextAndInteractiveOutlineRemainReadableOverBothOpaqueSurfaces(bool dark)
    {
        var resources = new ResourceDictionary();
        AdaptiveThemePaletteFactory.ApplyDemoCoreResources(resources, dark, highContrast: false);
        var text = ColorOf(resources, "GscBlueprintSecondaryTextBrush");
        var stroke = ColorOf(resources, "GscBlueprintControlOutlineBrush");

        foreach (var key in new[] { "GscBlueprintCanvasBrush", "GscBlueprintSurfaceBrush" })
        {
            var surface = ColorOf(resources, key);
            Assert.Equal(255, surface.A);
            Assert.True(Contrast(text, surface) >= 4.5, $"{key} text contrast");
            Assert.True(Contrast(stroke, surface) >= 3, $"{key} outline contrast");
        }

        // Reuse the same dictionary as runtime theme changes do.
        AdaptiveThemePaletteFactory.ApplyDemoCoreResources(resources, dark, highContrast: true);
        Assert.Equal(SystemColors.WindowColor, ColorOf(resources, "GscBlueprintCanvasBrush"));
        Assert.Equal(SystemColors.WindowColor, ColorOf(resources, "GscBlueprintSurfaceBrush"));
        Assert.Equal(SystemColors.WindowTextColor, ColorOf(resources, "GscBlueprintSecondaryTextBrush"));
        Assert.Equal(SystemColors.WindowTextColor, ColorOf(resources, "GscBlueprintControlOutlineBrush"));

        AdaptiveThemePaletteFactory.ApplyDemoCoreResources(resources, dark, highContrast: false);
        Assert.Equal(text, ColorOf(resources, "GscBlueprintSecondaryTextBrush"));
        Assert.Equal(stroke, ColorOf(resources, "GscBlueprintControlOutlineBrush"));
    }

    [Fact]
    public void VeryNarrowViewportBorrowsWidthWithoutPersistingSidebarPreference()
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            error = Record.Exception(() =>
            {
                var shell = new AcrylicProductionShellView { MotionEnabledProvider = () => false };
                var preferenceWrites = 0;
                shell.SidebarCollapsedChanged = _ => preferenceWrites++;
                shell.ApplyResponsiveLayout(713.33, 538);
                Assert.Equal(72d, shell.SidebarWidthForAudit);
                shell.SidebarCollapseButtonForAudit.RaiseEvent(
                    new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                shell.ApplyResponsiveLayout(714, 538);
                Assert.Equal(270d, shell.SidebarWidthForAudit);
                shell.ApplyResponsiveLayout(1040, 700);
                Assert.Equal(270d, shell.SidebarWidthForAudit);

                shell.ApplyResponsiveLayout(880, 640);
                Assert.Equal(270d, shell.SidebarWidthForAudit);
                shell.ApplyResponsiveLayout(879, 640);
                Assert.Equal(72d, shell.SidebarWidthForAudit);
                shell.ApplyResponsiveLayout(620, 500);
                Assert.Equal(72d, shell.SidebarWidthForAudit);
                shell.ApplyResponsiveLayout(710, 600);
                Assert.Equal(72d, shell.SidebarWidthForAudit);

                shell.ApplyResponsiveLayout(740, 640);
                Assert.Equal(72d, shell.SidebarWidthForAudit);
                shell.ApplyResponsiveLayout(919, 640);
                Assert.Equal(72d, shell.SidebarWidthForAudit);
                shell.ApplyResponsiveLayout(920, 640);
                Assert.Equal(270d, shell.SidebarWidthForAudit);
                Assert.Equal(0, preferenceWrites);
            });
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(15)));
        Assert.Null(error);
    }

    private static Color ColorOf(ResourceDictionary resources, string key) =>
        Assert.IsType<SolidColorBrush>(resources[key]).Color;

    private static double Contrast(Color a, Color b)
    {
        double Linear(byte channel)
        {
            var relative = channel / 255d;
            return relative <= .04045 ? relative / 12.92 : Math.Pow((relative + .055) / 1.055, 2.4);
        }
        double Y(Color color) => .2126 * Linear(color.R) + .7152 * Linear(color.G) + .0722 * Linear(color.B);
        var first = Y(a);
        var second = Y(b);
        return (Math.Max(first, second) + .05) / (Math.Min(first, second) + .05);
    }
}
