using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite.Infrastructure;
using GameSaveCenter.Playnite.Settings;
using GameSaveCenter.Playnite.ViewModels;
using GameSaveCenter.Playnite.Views;
using Xunit;

namespace GameSaveCenter.Playnite.Tests;

[Collection("R23ProductionResourcesWpf")]
public sealed class MaintenanceCompactPresentationTests
{
    [Fact]
    public void MaintenanceDiagnosticsKeepReadableTriageAndCloudFiltersWithoutOverflow()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            Window? window = null;
            try
            {
                application.Resources["BaseTextBlockStyle"] = new Style(typeof(TextBlock));
                var state = new MaintenanceFixture();
                var view = new MaintenanceView { DataContext = state };
                window = new Window
                {
                    Content = view,
                    Width = 620,
                    Height = 500,
                    WindowStyle = WindowStyle.None,
                    ShowInTaskbar = false,
                    Opacity = 0.01
                };
                window.Show();
                var mainTabs = Assert.IsType<TabControl>(view.FindName("MaintenanceTabControl"));
                var diagnosticsTabs = Assert.IsType<TabControl>(view.FindName("MaintenanceDiagnosticsSubTabs"));
                var filters = Assert.IsType<WrapPanel>(view.FindName("CloudTransferFilterActions"));
                foreach (var theme in new[] { GameSaveCenterThemeMode.Dark, GameSaveCenterThemeMode.Light })
                {
                    var palette = AdaptiveThemePaletteFactory.CreateWithHighContrastOverride(view,
                        glassEnabled: true, strengthPercent: 78, themeMode: theme, highContrastOverride: false);
                    AdaptiveThemePaletteFactory.ApplyRuntimeThemeResources(view.Resources, palette, glassEnabled: true, motionEnabled: true);

                    mainTabs.SelectedIndex = 0;
                    diagnosticsTabs.SelectedIndex = 0;
                    Size(620, 500);
                    var triage = Children<Border>(view).Where(element => element.Name == "FindingTriageCard" && element.IsVisible).ToArray();
                    Assert.Equal(3, triage.Length);
                    foreach (var card in triage)
                    {
                        Assert.InRange(card.ActualHeight, 14, 44);
                        Assert.Equal("查看分类的处理说明。", ToolTipService.GetToolTip(card));
                        Assert.Equal(ToolTipService.GetToolTip(card), AutomationProperties.GetHelpText(card));
                    }
                    var menu = Assert.IsType<GameSaveCenter.Playnite.Controls.Button>(view.FindName("DiagnosticsQuickMenu"));
                    Assert.True(menu.IsVisible);
                    Assert.Contains(menu.ContextMenu.Items.OfType<MenuItem>(), item => Equals(item.Header, "导出诊断包…"));
                    Size(1280, 800);
                    Assert.True(menu.IsVisible);

                    diagnosticsTabs.SelectedIndex = 1;
                    Size(980, 720);
                    var health = view.DiagnosticHealthPanelElement;
                    var inspection = Assert.IsType<Border>(view.FindName("MaintenanceHealthInspectionSummary"));
                    Assert.Equal(6, health.Children.Count);
                    Assert.True(inspection.IsVisible && !health.Children.Contains(inspection));
                    Assert.Contains(Children<TextBlock>(health), element => element.Text == "不可用");

                    mainTabs.SelectedIndex = 1;
                    Size(620, 500);
                    Assert.True(filters.IsVisible);
                    var children = filters.Children.OfType<FrameworkElement>().Where(child => child.IsVisible).ToArray();
                    Assert.Equal(7, children.Length); // five filters, refresh, clear. Details needs a selected transfer.
                    Assert.True(children.Select(child => Math.Round(System.Windows.Controls.Primitives.LayoutInformation.GetLayoutSlot(child).Y)).Distinct().Count() > 1);
                    AssertWithinFilterBounds(children, filters);
                    var gameInput = Assert.IsType<TextBox>(view.FindName("CloudTransferGameInput"));
                    var gamePrompt = Children<TextBlock>(filters).Single(label => label.Text == "游戏名称 / ID");
                    Assert.True(gamePrompt.IsVisible);
                    gameInput.SetCurrentValue(TextBox.TextProperty, "合成游戏");
                    Size(620, 500);
                    Assert.False(gamePrompt.IsVisible);
                    gameInput.SetCurrentValue(TextBox.TextProperty, string.Empty);
                    Assert.True(Assert.IsType<DataGrid>(view.FindName("CloudTransferGrid")).ActualHeight > 90);

                    Size(1280, 800);
                    AssertWithinFilterBounds(children, filters);
                    Assert.Single(children.Select(child => Math.Round(System.Windows.Controls.Primitives.LayoutInformation.GetLayoutSlot(child).Y)).Distinct());
                }

                void Size(double width, double height)
                {
                    window.Width = width;
                    window.Height = height;
                    view.ApplyResponsiveLayout(width, height);
                    window.UpdateLayout();
                    window.Dispatcher.Invoke(DispatcherPriority.Render, new Action(() => { }));
                    window.UpdateLayout();
                }
            }
            catch (Exception exception)
            {
                failure = exception;
            }
            finally
            {
                window?.Close();
                application.Shutdown();
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        Assert.Null(failure);
    }

    private static void AssertWithinFilterBounds(IEnumerable<FrameworkElement> children, FrameworkElement filters)
    {
        Assert.All(children, child =>
        {
            var offset = child.TranslatePoint(new Point(), filters);
            Assert.True(offset.X >= -0.5
                && offset.X + child.ActualWidth <= filters.ActualWidth + 0.5d,
                $"Filter '{AutomationProperties.GetName(child)}' clipped at {offset.X + child.ActualWidth:0.##}/{filters.ActualWidth:0.##} DIP.");
            Assert.True(child.ActualHeight > 0);
        });
    }

    private static IEnumerable<T> Children<T>(DependencyObject node) where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(node); ++index)
        {
            var child = VisualTreeHelper.GetChild(node, index);
            if (child is T result) yield return result;
            foreach (var item in Children<T>(child)) yield return item;
        }
    }

    private sealed class MaintenanceFixture
    {
        public DashboardSnapshotDto Snapshot { get; } = new();
        public bool CloudTransferHasActiveFilters => true;
        public string CloudTransferGameFilter { get; set; } = string.Empty;
        public string CloudTransferSourceDeviceFilter { get; set; } = string.Empty;
        public bool MaintenanceStateOverlayVisible => false;
        public CloudTransferSummaryDto CloudTransferViewSummary { get; } = new();
        public IReadOnlyList<FindingTriageGroup> FindingTriageGroups { get; } = new[]
        {
            new FindingTriageGroup(FindingImpactGroup.Immediate, "需立即处理", "查看分类的处理说明。", 1),
            new FindingTriageGroup(FindingImpactGroup.Recommended, "建议处理", "查看分类的处理说明。", 2),
            new FindingTriageGroup(FindingImpactGroup.Information, "信息项", "查看分类的处理说明。", 3)
        };
    }
}
