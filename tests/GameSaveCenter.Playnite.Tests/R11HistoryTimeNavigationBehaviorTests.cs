using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using GameSaveCenter.Contracts;
using GameSaveCenter.Playnite;
using GameSaveCenter.Playnite.Infrastructure;
using GameSaveCenter.Playnite.Settings;
using GameSaveCenter.Playnite.ViewModels;
using GameSaveCenter.Playnite.Views;
using Xunit;
using Ellipse = System.Windows.Shapes.Ellipse;
using Rectangle = System.Windows.Shapes.Rectangle;

namespace GameSaveCenter.Playnite.Tests;

public sealed class R11HistoryTimeNavigationBehaviorTests
{
    [Fact]
    public void CalendarDayKeepsTodayAndSelectionIndependentAcrossLocalMidnight()
    {
        var march = new DateTime(2026, 3, 31);
        var april = march.AddDays(1);
        var day = new BackupCalendarDay { Date = march, Count = 2 };
        day.UpdateState(march.AddHours(23), march);
        Assert.True(day.IsToday);
        Assert.True(day.IsSelected);
        Assert.Equal("2", day.CountLabel);
        Assert.Contains("今天，正在筛选", day.AccessibleLabel);

        day.UpdateState(april, march);
        Assert.False(day.IsToday);
        Assert.True(day.IsSelected);
        Assert.DoesNotContain("今天", day.AccessibleLabel);
        Assert.Contains("正在筛选", day.AccessibleLabel);

        day.UpdateState(april, null);
        Assert.False(day.IsSelected);
        Assert.DoesNotContain("正在筛选", day.AccessibleLabel);
        Assert.Equal("2", day.CountLabel);
    }

    [Fact]
    public void CalendarPanelStaysCollapsedWhenOpenStateIsUnavailable()
    {
        RunSta(() =>
        {
            var view = new SaveCenterView();
            var window = new Window { Width = 620, Height = 500, Content = view, ShowInTaskbar = false };
            try
            {
                window.Show();
                PumpLayout(window);

                var calendarPanel = Assert.IsType<Border>(view.FindName("BackupCalendarPanel"));
                Assert.Equal(Visibility.Collapsed, calendarPanel.Visibility);
                Assert.Equal(0, calendarPanel.ActualHeight);
                Assert.Equal(0, Assert.IsType<Border>(view.FindName("BackupCalendarScrollExtent")).Height);

                view.DataContext = new object();
                PumpLayout(window);

                Assert.Equal(Visibility.Collapsed, calendarPanel.Visibility);
                Assert.Equal(0, calendarPanel.ActualHeight);
                Assert.Equal(0, Assert.IsType<Border>(view.FindName("BackupCalendarScrollExtent")).Height);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void CalendarScrollUsesReachableOffsetOnFirstPassWithFractionalExtentShortfall()
    {
        RunSta(() =>
        {
            var model = CreateBareDashboardViewModel();
            SetField(model, "isBackupCalendarOpen", true);
            var view = new SaveCenterView { DataContext = model, PreferencePersistenceOverrideForBehaviorTest = () => { } };
            var window = new Window { Width = 620, Height = 500, Content = view, ShowInTaskbar = false };
            try
            {
                var panel = Assert.IsType<Border>(view.FindName("BackupCalendarPanel"));
                var viewer = Assert.IsType<ScrollViewer>(view.FindName("SaveHistoryPageScrollViewer"));
                var spacer = Assert.IsType<Border>(view.FindName("BackupCalendarScrollExtent"));
                // Keep a finite scroll range independent of the month and host font metrics.
                Assert.IsType<Border>(view.FindName("SaveHistoryTableFrame")).MinHeight = 600;
                spacer.MaxHeight = 0;
                window.Show();
                PumpLayout(window);
                viewer.ScrollToVerticalOffset(0);
                window.UpdateLayout();
                Assert.True(panel.IsVisible && viewer.ScrollableHeight > 0);
                Assert.Equal(0, viewer.VerticalOffset);

                // Reproduce a 150% rounding deficit (2/3 DIP) even on a 100% CI desktop.
                var bottom = panel.TranslatePoint(new Point(0, panel.ActualHeight), viewer).Y;
                panel.RenderTransform = new TranslateTransform(0,
                    viewer.ViewportHeight + viewer.ScrollableHeight + 2d / 3 - bottom);
                window.UpdateLayout();
                Assert.Equal(2d / 3, panel.TranslatePoint(new Point(0, panel.ActualHeight), viewer).Y
                    - viewer.ViewportHeight - viewer.ScrollableHeight, 3);

                Invoke(view, "EnsureBackupCalendarPanelVisible");
                window.UpdateLayout();

                Assert.Equal(viewer.ScrollableHeight, viewer.VerticalOffset, 3);
                Assert.InRange(panel.TranslatePoint(new Point(0, panel.ActualHeight), viewer).Y,
                    viewer.ViewportHeight, viewer.ViewportHeight + 1);
            }
            finally { window.Close(); }
        });
    }

    [Theory]
    [InlineData(GameSaveCenterThemeMode.Light, false, 980, 640)]
    [InlineData(GameSaveCenterThemeMode.Dark, false, 980, 640)]
    [InlineData(GameSaveCenterThemeMode.Light, false, 1040, 700)]
    [InlineData(GameSaveCenterThemeMode.Dark, false, 620, 500)]
    [InlineData(GameSaveCenterThemeMode.Dark, true, 620, 500)]
    public void CalendarDisplaysTodayAndTheActiveDateWithoutRecreatingTheDayButton(
        GameSaveCenterThemeMode theme, bool highContrast, double windowWidth, double windowHeight)
    {
        RunSta(() =>
        {
            var model = CreateBareDashboardViewModel();
            var today = DateTime.Today;
            var month = new DateTime(today.Year, today.Month, 1);
            var blankDays = ((int)month.DayOfWeek + 6) % 7;
            var emptyDayDate = today.Day < DateTime.DaysInMonth(today.Year, today.Month)
                ? today.AddDays(1)
                : today.AddDays(-1);
            var days = new BatchObservableCollection<BackupCalendarDay>(
                Enumerable.Range(0, blankDays).Select(_ => new BackupCalendarDay())
                    .Concat(Enumerable.Range(1, DateTime.DaysInMonth(today.Year, today.Month)).Select(day =>
                    {
                        var date = month.AddDays(day - 1);
                        return new BackupCalendarDay
                        {
                            Date = date,
                            Count = date.Date == today.Date ? 10_000 : date.Date == today.AddDays(-2).Date ? 1 : 0
                        };
                    })));
            var currentDay = days.Single(day => day.Date == today);
            var emptyDay = days.Single(day => day.Date == emptyDayDate.Date);
            SetField(model, "backupCalendarMonth", month);
            SetField(model, "<BackupCalendarDays>k__BackingField", days);
            SetField(model, "isBackupCalendarOpen", true);
            Invoke(model, "UpdateBackupCalendarDayStates");

            var view = new SaveCenterView { DataContext = model, PreferencePersistenceOverrideForBehaviorTest = () => { } };
            var palette = AdaptiveThemePaletteFactory.CreateWithHighContrastOverride(view, true, 78, theme, highContrast);
            AdaptiveThemePaletteFactory.ApplyRuntimeThemeResources(view.Resources, palette, glassEnabled: false, motionEnabled: false);
            AdaptiveThemePaletteFactory.SetHighContrastActive(view, highContrast);
            var window = new Window { Width = windowWidth, Height = windowHeight, Content = view, ShowInTaskbar = false };
            try
            {
                currentDay.UpdateState(DateTime.MinValue, null);
                emptyDay.UpdateState(DateTime.MinValue, null);
                window.Show();
                window.Activate();
                PumpLayout(window);
                var calendarCard = Assert.IsType<Border>(view.FindName("BackupCalendarPanel"));
                Assert.Equal(Visibility.Visible, calendarCard.Visibility);
                var historyTableFrame = Assert.IsType<Border>(view.FindName("SaveHistoryTableFrame"));
                var historyGrid = Assert.IsType<DataGrid>(view.FindName("SaveHistoryGrid"));
                var historyScrollViewer = Assert.IsType<ScrollViewer>(view.FindName("SaveHistoryPageScrollViewer"));
                var floatingOverlay = Assert.IsType<Canvas>(view.FindName("SaveHistoryFloatingOverlay"));
                var calendarToggle = Assert.IsAssignableFrom<ButtonBase>(view.FindName("BackupCalendarToggleButton"));
                var dayCellMinHeight = Assert.IsType<double>(view.TryFindResource("GscCalendarDayCellMinHeight"));
                var todayMarkerMargin = Assert.IsType<Thickness>(view.TryFindResource("GscCalendarTodayMarkerMargin"));
                var todayMarkerOffset = Assert.IsType<TranslateTransform>(view.TryFindResource("GscCalendarTodayMarkerOffsetTransform"));
                Assert.Same(floatingOverlay, calendarCard.Parent);
                Assert.Equal(5, Grid.GetRowSpan(floatingOverlay));
                Assert.Equal(2, Grid.GetRow(historyGrid));
                Assert.Equal(ScrollBarVisibility.Auto, historyScrollViewer.VerticalScrollBarVisibility);
                Assert.False(historyScrollViewer.CanContentScroll);
                Assert.InRange(calendarCard.ActualWidth, Math.Min(380, floatingOverlay.ActualWidth - 8) - 1, 380);
                Assert.True(calendarCard.ActualHeight > 150);
                Assert.Equal(30, dayCellMinHeight);
                Assert.Equal(new Thickness(0, 8, 8, 0), todayMarkerMargin);
                Assert.Equal(-32, todayMarkerOffset.X);
                Assert.Equal(12, todayMarkerOffset.Y);
                Assert.Equal(40d, todayMarkerMargin.Right + Math.Abs(todayMarkerOffset.X));
                Assert.Equal(20d, todayMarkerMargin.Top + todayMarkerOffset.Y);
                Assert.True(calendarCard.ActualWidth <= 380);
                var expandedHistoryTop = historyGrid.TransformToAncestor(historyTableFrame).Transform(new Point(0, 0)).Y;
                var openHistoryExtent = historyScrollViewer.ExtentHeight;
                var calendarPanelOrigin = calendarCard.TranslatePoint(new Point(0, 0), historyTableFrame);
                var calendarToggleBounds = calendarToggle
                    .TransformToAncestor(historyTableFrame)
                    .TransformBounds(new Rect(new Point(0, 0), calendarToggle.RenderSize));
                Assert.InRange(calendarPanelOrigin.Y, calendarToggleBounds.Bottom + 7, calendarToggleBounds.Bottom + 10);
                var calendarBoundsInViewport = calendarCard
                    .TransformToAncestor(historyScrollViewer)
                    .TransformBounds(new Rect(new Point(0, 0), calendarCard.RenderSize));
                var calendarToggleBoundsInViewport = calendarToggle
                    .TransformToAncestor(historyScrollViewer)
                    .TransformBounds(new Rect(new Point(0, 0), calendarToggle.RenderSize));
                CaptureCalendarEvidence(view, calendarCard, theme, highContrast, windowWidth, windowHeight, "overlay-open");
                Assert.True(calendarBoundsInViewport.Top >= -1
                    && calendarBoundsInViewport.Bottom <= historyScrollViewer.ViewportHeight + 1,
                    $"The complete calendar should be visible after opening. panel={calendarBoundsInViewport}; viewport={historyScrollViewer.ViewportHeight:F1}; offset={historyScrollViewer.VerticalOffset:F1}; scrollable={historyScrollViewer.ScrollableHeight:F1}; spacer={((FrameworkElement)view.FindName("BackupCalendarScrollExtent")).Height:F1}.");
                Assert.True(calendarToggleBoundsInViewport.Top >= -1
                    && calendarToggleBoundsInViewport.Bottom <= historyScrollViewer.ViewportHeight + 1,
                    $"The calendar trigger should remain visible while the picker is open. trigger={calendarToggleBoundsInViewport}; viewport={historyScrollViewer.ViewportHeight:F1}.");

                model.IsBackupCalendarOpen = false;
                PumpLayout(window);
                var closedHistoryTopBeforeInteractions = historyGrid.TransformToAncestor(historyTableFrame).Transform(new Point(0, 0)).Y;
                Assert.Equal(expandedHistoryTop, closedHistoryTopBeforeInteractions, 1);
                Assert.True(historyScrollViewer.ExtentHeight <= openHistoryExtent + 1);
                Assert.Equal(0, Assert.IsType<Border>(view.FindName("BackupCalendarScrollExtent")).Height);
                model.IsBackupCalendarOpen = true;
                // The bare model suppresses the host's scheduled RaiseCommandStatesCore.
                CommandManager.InvalidateRequerySuggested();
                PumpLayout(window);

                var weekdayHeader = FindVisualChildren<UniformGrid>(calendarCard)
                    .Single(panel => AutomationProperties.GetName(panel) == "星期标题");
                Assert.Equal("星期标题", AutomationProperties.GetName(weekdayHeader));
                var weekdayLabels = FindVisualChildren<TextBlock>(weekdayHeader).ToArray();
                Assert.Equal(new[] { "一", "二", "三", "四", "五", "六", "日" }, weekdayLabels.Select(label => label.Text));
                var semanticWeekdayBrush = Assert.IsType<SolidColorBrush>(view.TryFindResource("GscSecondaryTextBrush"));
                Assert.All(weekdayLabels, label =>
                {
                    Assert.True(label.IsVisible);
                    Assert.Equal(TextAlignment.Center, label.TextAlignment);
                    Assert.Equal(FontWeights.SemiBold, label.FontWeight);
                    var foreground = Assert.IsType<SolidColorBrush>(label.Foreground);
                    Assert.Equal(semanticWeekdayBrush.Color, foreground.Color);
                });
                if (highContrast)
                {
                    Assert.Equal(SystemColors.ControlTextColor, semanticWeekdayBrush.Color);
                }

                var beforeCurrentButton = FindVisualChildren<ButtonBase>(calendarCard).Single(button => AutomationProperties.GetName(button) == currentDay.AccessibleLabel);
                var beforeEmptyButton = FindVisualChildren<ButtonBase>(calendarCard).Single(button => AutomationProperties.GetName(button) == emptyDay.AccessibleLabel);
                Assert.Equal(beforeCurrentButton.ActualHeight, beforeEmptyButton.ActualHeight);
                Assert.Equal(dayCellMinHeight, beforeCurrentButton.MinHeight);
                Assert.Equal(new Thickness(0), beforeCurrentButton.BorderThickness);
                Assert.Equal(Colors.Transparent, Assert.IsType<SolidColorBrush>(beforeCurrentButton.Background).Color);
                var unchangedDayHeight = beforeCurrentButton.ActualHeight;
                var unselectedBorderThickness = beforeEmptyButton.BorderThickness.Left;
                Assert.Contains(FindVisualChildren<TextBlock>(beforeCurrentButton), text => text.IsVisible && text.Text == "999+");
                Assert.DoesNotContain(FindVisualChildren<Ellipse>(beforeEmptyButton), marker => marker.IsVisible);
                Assert.True(beforeEmptyButton.Focusable);
                Assert.True(beforeEmptyButton.IsEnabled, $"open={model.IsBackupCalendarOpen} day={emptyDay.Date} can={beforeEmptyButton.Command?.CanExecute(beforeEmptyButton.CommandParameter)} parameter={beforeEmptyButton.CommandParameter}");
                Assert.Contains(FindVisualChildren<TextBlock>(calendarCard), text => text.IsVisible && text.Text == "筛选日期");

                Invoke(model, "UpdateBackupCalendarDayStates");
                PumpLayout(window);
                var currentButton = FindVisualChildren<ButtonBase>(calendarCard).Single(button => AutomationProperties.GetName(button) == currentDay.AccessibleLabel);
                var emptyButton = FindVisualChildren<ButtonBase>(calendarCard).Single(button => AutomationProperties.GetName(button) == emptyDay.AccessibleLabel);
                Assert.Same(beforeCurrentButton, currentButton);
                Assert.Same(beforeEmptyButton, emptyButton);
                Assert.Contains(FindVisualChildren<Ellipse>(currentButton), marker => marker.IsVisible);
                var todayMarker = FindVisualChildren<Ellipse>(currentButton)
                    .Single(marker => marker.IsVisible && marker.Width == 5 && marker.Height == 5);
                Assert.Equal(todayMarkerMargin, todayMarker.Margin);
                var actualTodayMarkerOffset = Assert.IsType<TranslateTransform>(todayMarker.RenderTransform);
                Assert.Equal(todayMarkerOffset.X, actualTodayMarkerOffset.X);
                Assert.Equal(todayMarkerOffset.Y, actualTodayMarkerOffset.Y);
                var todayMarkerOrigin = todayMarker.TranslatePoint(new Point(0, 0), currentButton);
                var todayMarkerBounds = new Rect(todayMarkerOrigin, new Size(todayMarker.ActualWidth, todayMarker.ActualHeight));
                var currentButtonBounds = new Rect(new Point(0, 0), new Size(currentButton.ActualWidth, currentButton.ActualHeight));
                CaptureCalendarEvidence(view, calendarCard, theme, highContrast, windowWidth, windowHeight, "today-visible");
                Assert.True(currentButtonBounds.Contains(todayMarkerBounds),
                    $"The today marker must remain inside its day tile after translation. marker={todayMarkerBounds}; tile={currentButtonBounds}; actual={todayMarker.ActualWidth:F1}x{todayMarker.ActualHeight:F1}; panel={calendarCard.ActualWidth:F1}x{calendarCard.ActualHeight:F1}.");
                Assert.True(todayMarkerBounds.Left >= 1 && todayMarkerBounds.Top >= 1, "The today marker must keep an inset from the leading and top edges.");
                Assert.True(
                    currentButtonBounds.Right - todayMarkerBounds.Right >= todayMarkerMargin.Right + Math.Abs(todayMarkerOffset.X) - 1
                    && todayMarkerBounds.Top - currentButtonBounds.Top >= todayMarkerMargin.Top + todayMarkerOffset.Y - 1
                    && currentButtonBounds.Bottom - todayMarkerBounds.Bottom >= 1,
                    "The today marker must keep the configured trailing and top inset while staying inside the tile.");
                Assert.Contains(FindVisualChildren<TextBlock>(currentButton), text => text.IsVisible && text.Text == "999+");
                Assert.Equal(dayCellMinHeight, currentButton.MinHeight);
                Assert.Equal(unchangedDayHeight, currentButton.ActualHeight);

                var arrowStartDay = days.Single(day => day.Date?.Day == 15);
                var arrowStartButton = FindVisualChildren<ButtonBase>(calendarCard)
                    .Single(button => ReferenceEquals(button.DataContext, arrowStartDay));
                var arrowExpectedDates = new[]
                {
                    arrowStartDay.Date!.Value.AddDays(1),
                    arrowStartDay.Date.Value.AddDays(8),
                    arrowStartDay.Date.Value.AddDays(7),
                    arrowStartDay.Date.Value
                };
                var arrowKeys = new[] { Key.Right, Key.Down, Key.Left, Key.Up };
                Assert.Null(GetField<DateTime?>(model, "backupHistoryCalendarDay"));
                Assert.True(arrowStartButton.Focus());
                for (var index = 0; index < arrowKeys.Length; index++)
                {
                    var keyArgs = RaisePreviewKeyDown(arrowStartButton, arrowKeys[index]);
                    Assert.True(keyArgs.Handled);
                    PumpLayout(window);
                    var expectedDay = days.Single(day => day.Date == arrowExpectedDates[index]);
                    var expectedButton = FindVisualChildren<ButtonBase>(calendarCard)
                        .Single(button => ReferenceEquals(button.DataContext, expectedDay));
                    Assert.Same(expectedButton, Keyboard.FocusedElement);
                    arrowStartButton = expectedButton;
                }
                Assert.Null(GetField<DateTime?>(model, "backupHistoryCalendarDay"));

                var firstDay = days.First(day => day.Date.HasValue);
                var firstDayButton = FindVisualChildren<ButtonBase>(calendarCard)
                    .Single(button => ReferenceEquals(button.DataContext, firstDay));
                Assert.True(firstDayButton.Focus());
                var containedBoundaryArrow = RaisePreviewKeyDown(firstDayButton, Key.Left);
                Assert.True(containedBoundaryArrow.Handled);
                Assert.Same(firstDayButton, Keyboard.FocusedElement);
                Assert.Null(GetField<DateTime?>(model, "backupHistoryCalendarDay"));

                Assert.True(currentButton.Focus());
                Assert.Same(currentButton, Keyboard.FocusedElement);
                var moveToEmptyDay = emptyDay.Date!.Value > currentDay.Date!.Value
                    ? FocusNavigationDirection.Next
                    : FocusNavigationDirection.Previous;
                Assert.True(currentButton.MoveFocus(new TraversalRequest(moveToEmptyDay)));
                PumpLayout(window);
                Assert.Same(emptyButton, Keyboard.FocusedElement);
                RaiseKeyDown(emptyButton, window, Key.Enter);
                RaiseKeyUp(emptyButton, window, Key.Enter);
                PumpLayout(window);
                Assert.Same(emptyButton, FindVisualChildren<ButtonBase>(calendarCard).Single(button => AutomationProperties.GetName(button) == emptyDay.AccessibleLabel));
                Assert.Contains("正在筛选", emptyDay.AccessibleLabel);
                Assert.Equal(unselectedBorderThickness, emptyButton.BorderThickness.Left);
                var activeOutline = Assert.Single(FindVisualChildren<Rectangle>(emptyButton), marker => marker.IsVisible);
                Assert.True(activeOutline.ActualWidth >= emptyButton.ActualWidth - 8);
                Assert.Equal(unchangedDayHeight, emptyButton.ActualHeight);
                Assert.StartsWith($"本地日期 {emptyDay.Date:yyyy-MM-dd}", model.BackupHistoryRangeSummary);
                Assert.DoesNotContain("正在筛选", currentDay.AccessibleLabel);
                CaptureCalendarEvidence(view, calendarCard, theme, highContrast, windowWidth, windowHeight, "date-selected");

                var moveBackToToday = moveToEmptyDay == FocusNavigationDirection.Next
                    ? FocusNavigationDirection.Previous
                    : FocusNavigationDirection.Next;
                Assert.True(emptyButton.MoveFocus(new TraversalRequest(moveBackToToday)));
                PumpLayout(window);
                Assert.Same(currentButton, Keyboard.FocusedElement);
                Assert.Contains("今天", currentDay.AccessibleLabel);

                var clearRangeButton = FindVisualChildren<ButtonBase>(view)
                    .Single(button => string.Equals(button.Content as string, "清空范围", StringComparison.Ordinal));
                Assert.True(clearRangeButton.Focus());
                RaiseKeyDown(clearRangeButton, window, Key.Enter);
                RaiseKeyUp(clearRangeButton, window, Key.Enter);
                PumpLayout(window);
                Assert.DoesNotContain("本地日期", model.BackupHistoryRangeSummary);
                Assert.Equal(unselectedBorderThickness, emptyButton.BorderThickness.Left);
                Assert.DoesNotContain(FindVisualChildren<Rectangle>(emptyButton), marker => marker.IsVisible);

                SetField(model, "backupHistoryCalendarDay", today);
                Invoke(model, "UpdateBackupCalendarDayStates");
                PumpLayout(window);
                Assert.Contains("今天", currentDay.AccessibleLabel);
                Assert.Contains("正在筛选", currentDay.AccessibleLabel);
                var todaySelectionOutline = Assert.Single(
                    FindVisualChildren<Rectangle>(currentButton), marker => marker.IsVisible);
                Assert.True(todaySelectionOutline.ActualWidth >= currentButton.ActualWidth - 8);
                Assert.Equal(todayMarkerMargin, todayMarker.Margin);
                // Compare the previous 36/16 DIP inset with the adjusted 40/20 DIP inset without changing layout measure.
                var previousTodayMarkerOffset = new TranslateTransform(-28, 8);
                todayMarker.RenderTransform = previousTodayMarkerOffset;
                PumpLayout(window);
                var beforeInsetOrigin = todayMarker.TranslatePoint(new Point(0, 0), currentButton);
                CaptureCalendarEvidence(view, calendarCard, theme, highContrast, windowWidth, windowHeight, "today-selected-inset-36x16dip");
                todayMarker.RenderTransform = todayMarkerOffset;
                PumpLayout(window);
                var afterInsetOrigin = todayMarker.TranslatePoint(new Point(0, 0), currentButton);
                var deviceTransform = PresentationSource.FromVisual(window)!.CompositionTarget.TransformToDevice;
                var expectedHorizontalInsetPixels = Math.Round(Math.Abs(todayMarkerOffset.X - previousTodayMarkerOffset.X) * deviceTransform.M11);
                var expectedVerticalInsetPixels = Math.Round((todayMarkerOffset.Y - previousTodayMarkerOffset.Y) * deviceTransform.M22);
                // Use physical pixels because WPF layout rounding snaps each margin at the active monitor DPI.
                Assert.Equal(expectedHorizontalInsetPixels, (beforeInsetOrigin.X - afterInsetOrigin.X) * deviceTransform.M11, 3);
                Assert.Equal(expectedVerticalInsetPixels, (afterInsetOrigin.Y - beforeInsetOrigin.Y) * deviceTransform.M22, 3);
                CaptureCalendarEvidence(view, calendarCard, theme, highContrast, windowWidth, windowHeight, "today-selected-inset-40x20dip");
                SetField(model, "backupHistoryCalendarDay", null);
                Invoke(model, "UpdateBackupCalendarDayStates");
                PumpLayout(window);

                Assert.True(currentButton.Focus());
                RaisePreviewKeyDown(currentButton, Key.Escape);
                PumpLayout(window);
                Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(() => { }));
                PumpLayout(window);
                Assert.False(model.IsBackupCalendarOpen);
                Assert.Equal(Visibility.Collapsed, calendarCard.Visibility);
                var collapsedHistoryTop = historyGrid.TransformToAncestor(historyTableFrame).Transform(new Point(0, 0)).Y;
                Assert.Equal(expandedHistoryTop, collapsedHistoryTop, 1);
                Assert.True(calendarToggle.Focusable);
            }
            finally { window.Close(); }
        });
    }

    [Theory]
    [InlineData(GameSaveCenterThemeMode.Light, false, 980, 640)]
    [InlineData(GameSaveCenterThemeMode.Dark, false, 980, 640)]
    [InlineData(GameSaveCenterThemeMode.Light, false, 1040, 700)]
    [InlineData(GameSaveCenterThemeMode.Dark, false, 620, 500)]
    [InlineData(GameSaveCenterThemeMode.Dark, true, 620, 500)]
    public void CalendarEscapeRestoresFocusToTheEnabledToggle(
        GameSaveCenterThemeMode theme, bool highContrast, double windowWidth, double windowHeight)
    {
        RunSta(() =>
        {
            var model = CreateBareDashboardViewModel();
            using var picker = new GamePickerViewModel
            {
                SelectedItem = new GamePickerItem(new GameStatusDto
                {
                    PlayniteId = "calendar-focus-test-game",
                    Name = "日历焦点测试游戏"
                })
            };
            SetField(model, "gamePicker", picker);
            SetField(model, "currentWorkspace", WorkspaceKind.Saves);

            var today = DateTime.Today;
            var month = new DateTime(today.Year, today.Month, 1);
            var blankDays = ((int)month.DayOfWeek + 6) % 7;
            var days = new BatchObservableCollection<BackupCalendarDay>(
                Enumerable.Range(0, blankDays).Select(_ => new BackupCalendarDay())
                    .Concat(Enumerable.Range(1, DateTime.DaysInMonth(today.Year, today.Month)).Select(day =>
                    {
                        var date = month.AddDays(day - 1);
                        return new BackupCalendarDay { Date = date, Count = date.Date == today.Date ? 1 : 0 };
                    })));
            SetField(model, "backupCalendarMonth", month);
            SetField(model, "<BackupCalendarDays>k__BackingField", days);
            SetField(model, "isBackupCalendarOpen", true);
            Invoke(model, "UpdateBackupCalendarDayStates");

            var view = new SaveCenterView { DataContext = model, PreferencePersistenceOverrideForBehaviorTest = () => { } };
            var palette = AdaptiveThemePaletteFactory.CreateWithHighContrastOverride(view, true, 78, theme, highContrast);
            AdaptiveThemePaletteFactory.ApplyRuntimeThemeResources(view.Resources, palette, glassEnabled: false, motionEnabled: false);
            AdaptiveThemePaletteFactory.SetHighContrastActive(view, highContrast);
            var window = new Window { Width = windowWidth, Height = windowHeight, Content = view, ShowInTaskbar = false };
            try
            {
                window.Show();
                window.Activate();
                PumpLayout(window);

                var calendarPanel = Assert.IsType<Border>(view.FindName("BackupCalendarPanel"));
                var historyTableFrame = Assert.IsType<Border>(view.FindName("SaveHistoryTableFrame"));
                var historyGrid = Assert.IsType<DataGrid>(view.FindName("SaveHistoryGrid"));
                var historyScrollViewer = Assert.IsType<ScrollViewer>(view.FindName("SaveHistoryPageScrollViewer"));
                var saveCenterTabs = Assert.IsType<TabControl>(FindVisualChildren<TabControl>(view).Single());
                var floatingOverlay = Assert.IsType<Canvas>(view.FindName("SaveHistoryFloatingOverlay"));
                var calendarToggle = Assert.IsAssignableFrom<ButtonBase>(view.FindName("BackupCalendarToggleButton"));
                Assert.True(calendarToggle.IsEnabled);
                Assert.True(calendarToggle.Command?.CanExecute(null));
                Assert.Same(floatingOverlay, calendarPanel.Parent);
                Assert.Equal(2, Grid.GetRow(historyGrid));

                var todayDay = days.Single(day => day.Date?.Date == today.Date);
                var todayButton = FindVisualChildren<ButtonBase>(calendarPanel)
                    .Single(button => ReferenceEquals(button.DataContext, todayDay));
                Assert.True(todayButton.Focus());
                Assert.Same(todayButton, Keyboard.FocusedElement);

                var expandedHistoryTop = historyGrid.TransformToAncestor(historyTableFrame).Transform(new Point(0, 0)).Y;
                var openHistoryExtent = historyScrollViewer.ExtentHeight;
                RaisePreviewKeyDown(todayButton, Key.Escape);
                PumpLayout(window);
                Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(() => { }));
                PumpLayout(window);

                Assert.False(model.IsBackupCalendarOpen);
                Assert.Equal(Visibility.Collapsed, calendarPanel.Visibility);
                var collapsedHistoryTop = historyGrid.TransformToAncestor(historyTableFrame).Transform(new Point(0, 0)).Y;
                Assert.Equal(expandedHistoryTop, collapsedHistoryTop, 1);
                Assert.True(historyScrollViewer.ExtentHeight <= openHistoryExtent + 1);
                Assert.Equal(0, Assert.IsType<Border>(view.FindName("BackupCalendarScrollExtent")).Height);
                Assert.Same(calendarToggle, Keyboard.FocusedElement);

                model.IsBackupCalendarOpen = true;
                PumpLayout(window);
                var outsideClick = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
                {
                    RoutedEvent = UIElement.PreviewMouseDownEvent
                };
                historyGrid.RaiseEvent(outsideClick);
                PumpLayout(window);
                Assert.False(model.IsBackupCalendarOpen);
                Assert.Equal(Visibility.Collapsed, calendarPanel.Visibility);
                var afterOutsideClickHistoryTop = historyGrid.TransformToAncestor(historyTableFrame).Transform(new Point(0, 0)).Y;
                Assert.Equal(expandedHistoryTop, afterOutsideClickHistoryTop, 1);
                Assert.Equal(0, Assert.IsType<Border>(view.FindName("BackupCalendarScrollExtent")).Height);

                model.IsBackupCalendarOpen = true;
                PumpLayout(window);
                var outsidePageClick = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
                {
                    RoutedEvent = UIElement.PreviewMouseDownEvent
                };
                saveCenterTabs.RaiseEvent(outsidePageClick);
                PumpLayout(window);
                Assert.False(model.IsBackupCalendarOpen);
                Assert.Equal(Visibility.Collapsed, calendarPanel.Visibility);
                Assert.Equal(expandedHistoryTop, historyGrid.TransformToAncestor(historyTableFrame).Transform(new Point(0, 0)).Y, 1);
                Assert.Equal(0, Assert.IsType<Border>(view.FindName("BackupCalendarScrollExtent")).Height);
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void GalleryHistoryReturnsToUnfilteredListInsteadOfFocusingNewestVersion()
    {
        RunSta(() =>
        {
            var now = DateTime.UtcNow;
            var model = CreateBareDashboardViewModel(Backup("newest", now), Backup("older", now.AddDays(-2)));
            SetField(model, "saveTabIndex", 4);
            model.BackupHistorySearchText = "newest";
            SetField(model, "isShowingFocusedHistoryBackup", true);

            Invoke(model, "OpenHistoryFromBackupGallery");

            Assert.Equal(0, model.SaveTabIndex);
            Assert.False(model.IsShowingFocusedHistoryBackup);
            Assert.Empty(model.BackupHistorySearchText);
            Assert.Equal(new[] { "newest", "older" }, model.BackupHistoryView.Cast<BackupVersionDto>().Select(item => item.BackupId));
        });
    }

    [Fact]
    public void GalleryHistoryRequestsInitialLoadAndKeepsFollowingTheVersionCollection()
    {
        RunSta(() =>
        {
            var model = CreateBareDashboardViewModel();
            SetField(model, "currentWorkspace", WorkspaceKind.Saves);
            SetField(model, "saveTabIndex", 4);
            WorkspaceKind? requested = null;
            model.WorkspaceLoadSchedulerOverrideForAudit = workspace => requested = workspace;

            Invoke(model, "OpenHistoryFromBackupGallery");
            var view = model.BackupHistoryView;
            var now = DateTime.UtcNow;
            model.Backups.ReplaceAll(new[] { Backup("newest", now) });
            model.Backups.ApplyBatch(() => model.Backups.Add(Backup("older", now.AddDays(-2))));

            Assert.Equal(WorkspaceKind.Saves, requested);
            Assert.Same(view, model.BackupHistoryView);
            Assert.Equal(new[] { "newest", "older" }, view.Cast<BackupVersionDto>().Select(item => item.BackupId));
        });
    }

    [Theory]
    [InlineData(-8, "备份前 8 分钟")]
    [InlineData(3, "备份后 3 分钟")]
    [InlineData(0, "与备份同一时间")]
    public void CoverCandidateUsesSelectedBackupTime(int minutes, string label)
    {
        var backup = new DateTime(2026, 10, 7, 12, 0, 0, DateTimeKind.Utc);
        var media = new MediaItemDto { OriginalPath = "castle.png", CapturedUtc = backup.AddMinutes(minutes) };
        var candidate = new DashboardViewModel.BackupCoverCandidate(media, backup);

        Assert.Same(media, candidate.Media);
        Assert.Equal(label + " · castle.png", candidate.Display);
    }

    [Theory]
    [InlineData(GameSaveCenterThemeMode.Light)]
    [InlineData(GameSaveCenterThemeMode.Dark)]
    public void GalleryBindsCardNavigationAndRecapSelectionInANarrowWindow(GameSaveCenterThemeMode theme)
    {
        RunSta(() =>
        {
            var now = DateTime.UtcNow;
            var state = new GalleryPageState(Backup("cover-version", now));
            var view = new SaveCenterView { DataContext = state };
            var palette = AdaptiveThemePaletteFactory.CreateWithHighContrastOverride(view, true, 78, theme, false);
            AdaptiveThemePaletteFactory.ApplyRuntimeThemeResources(view.Resources, palette, glassEnabled: true, motionEnabled: false);
            var window = new Window { Width = 980, Height = 640, Content = view, ShowInTaskbar = false };
            try
            {
                window.Show();
                PumpLayout(window);
                var gallery = FindVisualChildren<ListBox>(view).Single(item =>
                    AutomationProperties.GetName(item) == "带封面的存档进度");
                Assert.True(gallery.IsVisible);
                var open = FindVisualChildren<ButtonBase>(gallery).Single(item => Equals(item.Content, "查看存档版本"));
                InvokeClick(open);
                Assert.Same(state.BackupGalleryItems[0], state.Opened);
                var check = FindVisualChildren<CheckBox>(gallery).Single(item => Equals(item.Content, "加入回顾"));
                check.IsChecked = true;
                PumpLayout(window);
                Assert.True(state.BackupGalleryItems[0].IsSelected);
            }
            finally { window.Close(); }
        });
    }

    private sealed class GalleryPageState
    {
        public GalleryPageState(BackupVersionDto backup)
        {
            BackupGalleryItems = new[] { new BackupGalleryCardViewModel(new BackupCoverGalleryEntryDto { Backup = backup }, () => true) };
            OpenBackupGalleryVersionCommand = new RelayCommand(item => Opened = (BackupGalleryCardViewModel)item!);
        }

        public int SaveTabIndex { get; set; } = 4;
        public ReadWaitFeedback BackupSearchWait { get; } = new ReadWaitFeedback(() => { }, TimeSpan.FromMilliseconds(20));
        public ReadWaitFeedback ProgressRecapWait { get; } = new ReadWaitFeedback(() => { }, TimeSpan.FromMilliseconds(20));
        public BackupGalleryCardViewModel[] BackupGalleryItems { get; }
        public System.Windows.Input.ICommand OpenBackupGalleryVersionCommand { get; }
        public BackupGalleryCardViewModel? Opened { get; private set; }
    }

    [Theory]
    [InlineData(GameSaveCenterThemeMode.Light, 0, "停止等待当前历史查询")]
    [InlineData(GameSaveCenterThemeMode.Dark, 4, "取消生成回顾图预览")]
    public void ReadCancellationWaitsForSlowWorkAndReportsTheResultInTheSaveView(
        GameSaveCenterThemeMode theme, int tab, string automationName)
    {
        RunSta(() =>
        {
            var state = new GalleryPageState(Backup("cover-version", DateTime.UtcNow)) { SaveTabIndex = tab };
            var feedback = tab == 0 ? state.BackupSearchWait : state.ProgressRecapWait;
            var view = new SaveCenterView { DataContext = state };
            var palette = AdaptiveThemePaletteFactory.CreateWithHighContrastOverride(view, true, 78, theme, false);
            AdaptiveThemePaletteFactory.ApplyRuntimeThemeResources(view.Resources, palette, glassEnabled: true, motionEnabled: false);
            var window = new Window { Width = 760, Height = 640, Content = view, ShowInTaskbar = false };
            try
            {
                window.Show();
                PumpLayout(window);
                var cancel = FindVisualChildren<ButtonBase>(view).Single(item =>
                    AutomationProperties.GetName(item) == automationName);
                var calls = 0;
                feedback.Begin("等待读取", "已取消读取", () => calls++);
                feedback.End();
                PumpLayout(window);
                Assert.False(cancel.IsVisible);
                Assert.Empty(feedback.Text);

                feedback.Begin("等待读取", "已取消读取", () => calls++);
                var frame = new DispatcherFrame();
                var guard = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
                guard.Tick += (_, _) => frame.Continue = false;
                System.ComponentModel.PropertyChangedEventHandler revealed = (_, change) =>
                {
                    if (change.PropertyName == nameof(ReadWaitFeedback.ShowCancel) && feedback.ShowCancel) frame.Continue = false;
                };
                feedback.PropertyChanged += revealed;
                try { guard.Start(); Dispatcher.PushFrame(frame); }
                finally { guard.Stop(); feedback.PropertyChanged -= revealed; }
                PumpLayout(window);
                Assert.Equal("等待读取", feedback.Text);
                Assert.True(cancel.IsVisible && cancel.IsEnabled && cancel.Focusable);
                Assert.True(KeyboardNavigation.GetIsTabStop(cancel));

                InvokeClick(cancel);
                Assert.Equal(1, calls);
                Assert.Equal("正在取消…", feedback.Text);
                Assert.False(feedback.CancelCommand.CanExecute(null));
                feedback.End();
                PumpLayout(window);
                Assert.Equal("已取消读取", feedback.Text);
                Assert.False(cancel.IsVisible);
                feedback.Reset();
                Assert.Empty(feedback.Text);
            }
            finally { feedback.Reset(); window.Close(); }
        });
    }

    [Fact]
    public void RecapPngPreservesTheRenderedPreviewAndCleansUpAfterFailedPublish()
    {
        RunSta(() =>
        {
            var root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "gsc-recap-tests", Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(root);
            try
            {
                var pixels = new byte[] { 70, 105, 245, 255 };
                var photo = BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgra32, null, pixels, 4);
                var shortPreview = ProgressRecapRenderer.Render(new[]
                {
                    new ProgressRecapCard(photo, "2026-11-20", "王城门口"),
                    new ProgressRecapCard(null, "2026-11-24", "重新出发")
                });
                var preview = ProgressRecapRenderer.Render(new[]
                {
                    new ProgressRecapCard(photo, "2026-11-20", string.Concat(Enumerable.Repeat("沿着王城门口继续探索。", 14))),
                    new ProgressRecapCard(null, "2026-11-24", "重新出发")
                });
                Assert.True(preview.IsFrozen);
                Assert.True(preview.PixelHeight > shortPreview.PixelHeight);
                var destination = System.IO.Path.Combine(root, "recap.png");
                ProgressRecapRenderer.SavePng(preview, destination);
                using (var stream = System.IO.File.OpenRead(destination))
                {
                    var png = new PngBitmapDecoder(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0];
                    Assert.Equal(preview.PixelWidth, png.PixelWidth);
                    Assert.Equal(preview.PixelHeight, png.PixelHeight);
                    Assert.Equal(ReadPixels(preview), ReadPixels(png));
                }
                var occupied = System.IO.Path.Combine(root, "existing");
                System.IO.Directory.CreateDirectory(occupied);
                Assert.ThrowsAny<System.IO.IOException>(() => ProgressRecapRenderer.SavePng(preview, occupied));
                Assert.True(System.IO.Directory.Exists(occupied));
                Assert.Equal(new[] { destination }, System.IO.Directory.GetFiles(root));
            }
            finally { System.IO.Directory.Delete(root, true); }
        });
    }

    [Fact]
    public void DiskFullAfterPartialRecapWritePreservesTheTargetAndCanRetryTheSamePreview()
    {
        RunSta(() =>
        {
            var root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "gsc-recap-full", Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(root);
            try
            {
                var destination = System.IO.Path.Combine(root, "recap.png");
                var oldPreview = ProgressRecapRenderer.Render(new[]
                {
                    new ProgressRecapCard(null, "2026-11-20", "原始起点"),
                    new ProgressRecapCard(null, "2026-11-21", "原始终点")
                });
                ProgressRecapRenderer.SavePng(oldPreview, destination);
                var originalBytes = System.IO.File.ReadAllBytes(destination);

                var model = CreateBareDashboardViewModel();
                var first = GalleryCard(model, "game", "start", "新起点");
                var second = GalleryCard(model, "game", "finish", "新终点");
                AddGalleryCard(model, first);
                AddGalleryCard(model, second);
                first.IsSelected = true;
                second.IsSelected = true;
                model.MoveProgressRecapItemUpCommand.Execute(model.ProgressRecapOrderItems[1]);
                var order = model.ProgressRecapOrderItems.Select(item => item.Backup.BackupId).ToArray();
                var preview = ProgressRecapRenderer.Render(model.ProgressRecapOrderItems
                    .Select(item => new ProgressRecapCard(null, "2026-11-22", item.Backup.Comment)).ToArray());

                var error = Assert.Throws<System.IO.IOException>(() =>
                    ProgressRecapRenderer.WritePngAtomically(destination, stream =>
                    {
                        stream.WriteByte(0x89);
                        stream.Flush();
                        Assert.Equal(1L, stream.Position);
                        throw new System.IO.IOException("Synthetic disk full", unchecked((int)0x80070070));
                    }));
                Assert.Equal(unchecked((int)0x80070070), error.HResult);
                Assert.Equal("目标磁盘空间不足。请释放空间，或选择其他目录再保存。",
                    DashboardViewModel.DescribeProgressRecapSaveFailure(new InvalidOperationException("Encoder failed", error)));
                Assert.Equal("无法保存回顾图",
                    DashboardViewModel.DescribeProgressRecapSaveFailure(new UnauthorizedAccessException()));
                Assert.Equal(originalBytes, System.IO.File.ReadAllBytes(destination));
                Assert.Equal(new[] { destination }, System.IO.Directory.GetFiles(root));
                Assert.Equal(new[] { "finish", "start" }, order);
                Assert.Equal(order, model.ProgressRecapOrderItems.Select(item => item.Backup.BackupId));
                Assert.True(first.IsSelected && second.IsSelected);

                ProgressRecapRenderer.SavePng(preview, destination);
                Assert.NotEqual(originalBytes, System.IO.File.ReadAllBytes(destination));
                using var file = System.IO.File.OpenRead(destination);
                var exported = new PngBitmapDecoder(file, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0];
                Assert.Equal(preview.PixelWidth, exported.PixelWidth);
                Assert.Equal(preview.PixelHeight, exported.PixelHeight);
                Assert.Equal(ReadPixels(preview), ReadPixels(exported));
            }
            finally { System.IO.Directory.Delete(root, true); }
        });
    }

    [Fact]
    public void ProgressRecapCommandsKeepTheCapturedOrderWhenMoreGalleryItemsAreAppended()
    {
        var model = CreateBareDashboardViewModel();
        var first = GalleryCard(model, "game", "a", "起点");
        var second = GalleryCard(model, "game", "b", "王城外");
        var third = GalleryCard(model, "game", "c", "王城前");

        AddGalleryCard(model, first);
        AddGalleryCard(model, second);
        first.IsSelected = true;
        second.IsSelected = true;
        AddGalleryCard(model, third); // Represents a later gallery page.
        third.IsSelected = true;

        var moved = model.ProgressRecapOrderItems[2];
        model.MoveProgressRecapItemUpCommand.Execute(moved);
        model.MoveProgressRecapItemUpCommand.Execute(moved);

        Assert.Equal(new[] { "c", "a", "b" }, model.ProgressRecapOrderItems.Select(item => item.Backup.BackupId));
        Assert.Equal("第 1 项，共 3 项", moved.PositionLabel);

        model.RemoveProgressRecapItemCommand.Execute(moved);
        Assert.False(third.IsSelected);
        Assert.Equal(2, model.ProgressRecapOrderItems.Count);
        Assert.Equal("第 1 项，共 2 项", model.ProgressRecapOrderItems[0].PositionLabel);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LeavingGalleryTabClearsOnlyThePendingPreviewAndKeepsTheRecapOrder(bool pending)
    {
        RunSta(() =>
        {
            using var requests = new LatestRequestCoordinator();
            var model = CreateBareDashboardViewModel();
            SetField(model, "currentWorkspace", WorkspaceKind.Saves);
            SetField(model, "saveTabIndex", 4);
            SetField(model, "progressRecapRequests", requests);
            var first = GalleryCard(model, "game", "a", "起点");
            var second = GalleryCard(model, "game", "b", "王城");
            AddGalleryCard(model, first);
            AddGalleryCard(model, second);
            first.IsSelected = true;
            second.IsSelected = true;
            var request = pending ? requests.Begin() : null;
            if (pending)
                SetField(model, "progressRecapStatus", "正在生成回顾图预览…");
            else
            {
                SetField(model, "progressRecapStatus", "预览包含 2 个进度");
                SetField(model, "progressRecapPreview", BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgra32, null, new byte[4], 4));
            }
            var completedPreview = model.ProgressRecapPreview;

            model.SaveTabIndex = 0;
            model.SaveTabIndex = 4;

            Assert.Equal(new[] { "a", "b" }, model.ProgressRecapOrderItems.Select(item => item.Backup.BackupId));
            Assert.Equal(pending ? string.Empty : "预览包含 2 个进度", model.ProgressRecapStatus);
            Assert.Same(completedPreview, model.ProgressRecapPreview);
            if (request != null) Assert.True(request.Token.IsCancellationRequested);
        });
    }

    private static byte[] ReadPixels(BitmapSource source)
    {
        var bitmap = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        var stride = bitmap.PixelWidth * 4;
        var pixels = new byte[stride * bitmap.PixelHeight];
        bitmap.CopyPixels(pixels, stride, 0);
        return pixels;
    }

    [Fact]
    public void PinsKeepBothSearchResultsOutsideTheLoadedHistory()
    {
        RunSta(() =>
        {
            var now = DateTime.UtcNow;
            var loaded = Backup("loaded", now);
            var first = Backup("older-A", now.AddDays(-40));
            var second = Backup("older-B", now.AddDays(-10));
            first.PlayniteId = second.PlayniteId = loaded.PlayniteId = "game";
            var model = CreateBareDashboardViewModel(loaded);
            using var picker = new GamePickerViewModel
            {
                SelectedItem = new GamePickerItem(new GameStatusDto { PlayniteId = "game", Name = "Demo" })
            };
            SetField(model, "gamePicker", picker);
            SetField(model, "currentWorkspace", WorkspaceKind.Saves);

            model.SelectedBackup = first;
            model.PinHistoryComparisonACommand.Execute(null);
            Assert.Same(first, model.CompareLeftBackup);
            Assert.Null(model.CompareRightBackup);
            model.BackupHistorySearchText = "other term";
            model.SelectedBackup = second;
            model.PinHistoryComparisonBCommand.Execute(null);

            Assert.Same(first, model.CompareLeftBackup);
            Assert.Same(second, model.CompareRightBackup);
            Assert.True(model.OpenPinnedHistoryComparisonCommand.CanExecute(null));
            Assert.Equal(new[] { first, second, loaded }, model.HistoryComparisonChoices);
            Assert.Single(model.Backups);
            model.ClearHistoryComparisonPinsCommand.Execute(null);
            Assert.False(model.HasPinnedHistoryComparison);
            Assert.Same(loaded, Assert.Single(model.HistoryComparisonChoices));
        });
    }

    [Fact]
    public void ArrivalAtTheTopInsertsOnceWithoutResettingExistingRows()
    {
        RunSta(() =>
        {
            var now = DateTime.UtcNow;
            var oldHead = Backup("old", now.AddMinutes(-1));
            var newHead = Backup("new", now);
            var model = CreateBareDashboardViewModel(oldHead);
            SetField(model, "selectedBackup", oldHead);
            var notifications = new List<System.Collections.Specialized.NotifyCollectionChangedAction>();
            model.Backups.CollectionChanged += (_, e) => notifications.Add(e.Action);
            var page = new BackupVersionPageDto
            {
                Items = new List<BackupVersionDto> { newHead, oldHead },
                TotalCount = 2
            };
            var apply = typeof(DashboardViewModel).GetMethod("ApplyBackupArrivalPage", BindingFlags.Instance | BindingFlags.NonPublic)!;

            Assert.True((bool)apply.Invoke(model, new object[] { page })!);
            Assert.True((bool)apply.Invoke(model, new object[] { page })!);
            Assert.Equal(new[] { newHead, oldHead }, model.Backups);
            Assert.Equal(System.Collections.Specialized.NotifyCollectionChangedAction.Add, Assert.Single(notifications));
            Assert.Same(oldHead, model.SelectedBackup);
            Assert.Same(newHead, Assert.Single(model.RecentBackupArrivals));
            Assert.False(model.HasPendingBackupArrivals);
        });
    }

    [Fact]
    public void CompletedBackupVersionEventRequestsHistoryReloadForItsGame()
    {
        var shouldReload = typeof(DashboardViewModel).GetMethod(
            "HasCompletedBackupVersionArrival",
            BindingFlags.Static | BindingFlags.NonPublic)!;
        var feed = new TaskChangeFeedDto
        {
            Changes = new List<TaskChangeEventDto>
            {
                new TaskChangeEventDto
                {
                    Task = new TaskStatusDto
                    {
                        TaskType = "Backup",
                        GameId = "game-a",
                        State = TaskState.Succeeded,
                        SourceReferences = new List<TaskSourceReferenceDto>
                        {
                            new TaskSourceReferenceDto
                            {
                                Kind = TaskSourceReferenceKind.BackupVersion,
                                PlayniteId = "game-a",
                                StableId = "backup-new"
                            }
                        }
                    }
                }
            }
        };

        Assert.True((bool)shouldReload.Invoke(null, new object[] { feed, "GAME-A" })!);
        Assert.False((bool)shouldReload.Invoke(null, new object[] { feed, "game-b" })!);

        feed.Changes[0].Task.State = TaskState.Running;
        Assert.False((bool)shouldReload.Invoke(null, new object[] { feed, "game-a" })!);
        feed.Changes[0].Task.State = TaskState.Succeeded;
        feed.Changes[0].Task.TaskType = "Restore";
        Assert.False((bool)shouldReload.Invoke(null, new object[] { feed, "game-a" })!);
        feed.Changes[0].Task.TaskType = "Backup";
        feed.Changes[0].Task.SourceReferences.Clear();
        Assert.False((bool)shouldReload.Invoke(null, new object[] { feed, "game-a" })!);
    }

    [Theory]
    [InlineData(GameSaveCenterThemeMode.Light)]
    [InlineData(GameSaveCenterThemeMode.Dark)]
    public void NewVersionsWaitOutsideTheViewportAndRevealTogetherOnlyOnRequest(GameSaveCenterThemeMode theme)
    {
        RunSta(() =>
        {
            var now = DateTime.UtcNow;
            var initial = Enumerable.Range(1, 40).Select(day => Backup($"old-{day}", now.AddDays(-day))).ToArray();
            var first = Backup("new-1", now.AddMinutes(-1));
            var second = Backup("new-2", now);
            var model = CreateBareDashboardViewModel(initial);
            SetField(model, "selectedBackup", initial[15]);
            var view = new SaveCenterView
            {
                DataContext = model,
                PreferencePersistenceOverrideForBehaviorTest = () => { },
                SystemMotionEnabledProviderForBehaviorTest = () => false
            };
            var palette = AdaptiveThemePaletteFactory.CreateWithHighContrastOverride(view, true, 78, theme, false);
            AdaptiveThemePaletteFactory.ApplyRuntimeThemeResources(view.Resources, palette, glassEnabled: true, motionEnabled: false);
            var window = new Window { Width = 980, Height = 640, Content = view, ShowInTaskbar = false };
            var apply = typeof(DashboardViewModel).GetMethod("ApplyBackupArrivalPage", BindingFlags.Instance | BindingFlags.NonPublic)!;
            try
            {
                window.Show();
                PumpLayout(window);
                view.ApplyResponsiveLayout(view.ActualWidth, view.ActualHeight);
                PumpLayout(window);
                var history = FindVisualChildren<DataGrid>(view).Single(grid => grid.Name == "SaveHistoryGrid");
                var scroll = (ScrollViewer)history.Template.FindName("DG_ScrollViewer", history);
                history.ScrollIntoView(initial[30]);
                PumpLayout(window);
                Assert.True(scroll.VerticalOffset > 0, $"History viewport={scroll.ViewportHeight}, extent={scroll.ExtentHeight}");
                Assert.True(model.IsReadingOlderBackups, "The history view must report that older rows are visible.");
                FocusManager.SetFocusedElement(window, history);
                var offset = scroll.VerticalOffset;
                var currency = history.CurrentItem;
                var focus = Keyboard.FocusedElement;
                var firstPage = new BackupVersionPageDto { Items = new[] { first }.Concat(initial).ToList(), TotalCount = 41 };
                var secondPage = new BackupVersionPageDto { Items = new[] { second, first }.Concat(initial).ToList(), TotalCount = 42 };
                Assert.True((bool)apply.Invoke(model, new object[] { firstPage })!);
                Assert.True((bool)apply.Invoke(model, new object[] { secondPage })!);
                Assert.True((bool)apply.Invoke(model, new object[] { secondPage })!);
                PumpLayout(window);
                Assert.Equal("有 2 个新版本", model.PendingBackupArrivalText);
                Assert.Equal(offset, scroll.VerticalOffset);
                Assert.Same(initial[15], history.SelectedItem);
                Assert.Same(currency, history.CurrentItem);
                Assert.Same(focus, Keyboard.FocusedElement);
                Assert.Same(history, FocusManager.GetFocusedElement(window));
                Assert.Equal(40, history.Items.Count);

                var reveal = FindVisualChildren<ButtonBase>(view).Single(button => button.Name == "SaveHistoryArrivalsButton");
                Assert.True(reveal.IsVisible);
                InvokeClick(reveal);
                PumpLayout(window);
                Assert.Same(second, history.SelectedItem);
                Assert.Same(second, history.CurrentItem);
                Assert.Equal(42, history.Items.Count);
                Assert.False(model.HasPendingBackupArrivals);
                Assert.Contains(second, model.RecentBackupArrivals);
                Assert.Contains(first, model.RecentBackupArrivals);
                Assert.Contains(FindVisualChildren<TextBlock>(history),
                    label => label.IsVisible && AutomationProperties.GetName(label) == "新版本");
                Assert.True((bool)apply.Invoke(model, new object[] { secondPage })!);
                Assert.False(model.HasPendingBackupArrivals);
            }
            finally { window.Close(); }
        });
    }

    [Fact]
    public void LocalCalendarRangesHandleTodayYesterdayAndUnknownDates()
    {
        var localNow = DateTime.SpecifyKind(new DateTime(2026, 11, 1, 12, 0, 0), DateTimeKind.Local);
        var today = Backup("today", localNow.Date.AddHours(9).ToUniversalTime());
        var yesterday = Backup("yesterday", localNow.Date.AddDays(-1).AddHours(23).ToUniversalTime());
        var older = Backup("older", localNow.Date.AddDays(-8).AddHours(12).ToUniversalTime());
        var unknown = Backup("unknown", DateTime.MinValue);

        Assert.True(BackupHistoryDateRange.Matches(today, BackupHistoryDateRange.Today, localNow));
        Assert.False(BackupHistoryDateRange.Matches(yesterday, BackupHistoryDateRange.Today, localNow));
        Assert.True(BackupHistoryDateRange.Matches(yesterday, BackupHistoryDateRange.Yesterday, localNow));
        Assert.True(BackupHistoryDateRange.Matches(today, BackupHistoryDateRange.Last7Days, localNow));
        Assert.False(BackupHistoryDateRange.Matches(older, BackupHistoryDateRange.Last7Days, localNow));
        Assert.False(BackupHistoryDateRange.Matches(unknown, BackupHistoryDateRange.Last30Days, localNow));
        Assert.True(BackupHistoryDateRange.Matches(unknown, BackupHistoryDateRange.All, localNow));
    }

    [Fact]
    public void DaylightSavingTransitionsUseTargetLocalDateAndUtcNavigationOrder()
    {
        var eastern = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
        var beforeSpringJump = new DateTime(2026, 3, 8, 6, 59, 0, DateTimeKind.Utc);
        var afterSpringJump = new DateTime(2026, 3, 8, 7, 1, 0, DateTimeKind.Utc);
        var priorLocalDay = Backup("prior-local-day", new DateTime(2026, 3, 8, 4, 59, 59, DateTimeKind.Utc));
        var firstLocalDayMinute = Backup("first-local-day-minute", new DateTime(2026, 3, 8, 5, 0, 0, DateTimeKind.Utc));

        Assert.Equal(new DateTime(2026, 3, 8, 1, 59, 0), BackupHistoryDateRange.ConvertUtcToLocal(beforeSpringJump, eastern));
        Assert.Equal(new DateTime(2026, 3, 8, 3, 1, 0), BackupHistoryDateRange.ConvertUtcToLocal(afterSpringJump, eastern));
        Assert.False(BackupHistoryDateRange.Matches(
            priorLocalDay,
            BackupHistoryDateRange.Today,
            new DateTime(2026, 3, 8, 12, 0, 0),
            eastern));
        Assert.True(BackupHistoryDateRange.Matches(
            firstLocalDayMinute,
            BackupHistoryDateRange.Today,
            new DateTime(2026, 3, 8, 12, 0, 0),
            eastern));

        var repeatedHourFirst = Backup("fall-first-utc", new DateTime(2026, 11, 1, 5, 30, 0, DateTimeKind.Utc));
        var repeatedHourSecond = Backup("fall-second-utc", new DateTime(2026, 11, 1, 6, 30, 0, DateTimeKind.Utc));
        Assert.Equal(
            BackupHistoryDateRange.ConvertUtcToLocal(repeatedHourFirst.CreatedUtc, eastern),
            BackupHistoryDateRange.ConvertUtcToLocal(repeatedHourSecond.CreatedUtc, eastern));
        Assert.Equal(new[] { "fall-second-utc", "fall-first-utc" },
            BackupHistoryDateRange.OrderForNavigation(new[] { repeatedHourFirst, repeatedHourSecond }, recentFirst: true)
                .Select(item => item.BackupId));
    }

    [Fact]
    public void NavigationKeepsSameSecondOrderStableAndLeavesUnknownLast()
    {
        var sameSecond = new DateTime(2026, 11, 1, 10, 0, 0, DateTimeKind.Utc);
        var items = new List<BackupVersionDto>
        {
            Backup("b", sameSecond),
            Backup("a", sameSecond),
            Backup("older", sameSecond.AddMinutes(-1)),
            Backup("unknown", DateTime.MinValue)
        };

        Assert.Equal(new[] { "a", "b", "older", "unknown" },
            BackupHistoryDateRange.OrderForNavigation(items, recentFirst: true).Select(item => item.BackupId));
        Assert.Equal(new[] { "older", "a", "b", "unknown" },
            BackupHistoryDateRange.OrderForNavigation(items, recentFirst: false).Select(item => item.BackupId));
    }

    [Fact]
    public void JumpStatusUsesRelativeTextAndFullTimeEvidence()
    {
        var timestamp = DateTime.UtcNow.AddDays(-2);
        var backup = Backup("jump-time", timestamp);
        var unknown = Backup("jump-unknown", DateTime.MinValue);

        var recent = DashboardViewModel.BuildBackupJumpStatusMessage(backup, recentFirst: true);
        var recentFull = DashboardViewModel.BuildBackupJumpStatusFullDisplay(backup, recentFirst: true);
        var earlier = DashboardViewModel.BuildBackupJumpStatusMessage(backup, recentFirst: false);
        var earlierFull = DashboardViewModel.BuildBackupJumpStatusFullDisplay(backup, recentFirst: false);

        Assert.Contains("已跳到最近版本", recent, StringComparison.Ordinal);
        Assert.Contains(backup.CreatedRelativeDisplay, recent, StringComparison.Ordinal);
        Assert.Contains(backup.CreatedFullDisplay, recentFull, StringComparison.Ordinal);
        Assert.Contains("已跳到较早版本", earlier, StringComparison.Ordinal);
        Assert.Contains(backup.CreatedRelativeDisplay, earlier, StringComparison.Ordinal);
        Assert.Contains(backup.CreatedFullDisplay, earlierFull, StringComparison.Ordinal);
        Assert.Contains(unknown.CreatedRelativeDisplay, DashboardViewModel.BuildBackupJumpStatusMessage(unknown, true), StringComparison.Ordinal);
        Assert.Contains(unknown.CreatedFullDisplay, DashboardViewModel.BuildBackupJumpStatusFullDisplay(unknown, true), StringComparison.Ordinal);
    }

    [Fact]
    public void SaveHistoryExposesLocalRangeAndNavigationCommandsWithoutReplacingTheBackupCollectionBinding()
    {
        var root = TestRepositoryContext.Root;
        var save = System.IO.File.ReadAllText(System.IO.Path.Combine(root, "src", "GameSaveCenter.Playnite", "Views", "SaveCenterView.xaml"));
        var saveCode = System.IO.File.ReadAllText(System.IO.Path.Combine(root, "src", "GameSaveCenter.Playnite", "Views", "SaveCenterView.xaml.cs"));
        var history = System.IO.File.ReadAllText(System.IO.Path.Combine(root, "src", "GameSaveCenter.Playnite", "ViewModels", "DashboardViewModel.BackupHistory.cs"));
        var range = System.IO.File.ReadAllText(System.IO.Path.Combine(root, "src", "GameSaveCenter.Playnite", "Infrastructure", "BackupHistoryDateRange.cs"));

        Assert.Contains("ItemsSource=\"{Binding Backups}\"", save);
        Assert.Contains("BackupHistoryRangeOptions", save);
        Assert.Contains("BackupHistoryRangeSummary", save);
        Assert.Contains("JumpToRecentBackupCommand", save);
        Assert.Contains("JumpToEarlierBackupCommand", save);
        Assert.Contains("BackupHistorySearchText", save);
        Assert.Contains("Command=\"{Binding SearchAllBackupHistoryCommand}\"", save);
        Assert.Contains("点击“搜索全部历史”", save);
        Assert.DoesNotContain("PreviewKeyUp=\"OnSaveHistorySearchPreviewKeyUp\"", save);
        Assert.Contains("StatusMessageFullDisplay, Mode=OneWay", System.IO.File.ReadAllText(System.IO.Path.Combine(root, "src", "GameSaveCenter.Playnite", "Views", "DashboardView.xaml")));
        Assert.Contains("SaveHistoryGrid.SetBinding(ItemsControl.ItemsSourceProperty", saveCode);
        Assert.Contains("nameof(DashboardViewModel.BackupHistoryView)", saveCode);
        Assert.Contains("BackupHistoryDateRange.Matches", history);
        Assert.Contains("ContainsBackupHistoryText", history);
        Assert.Contains("ThenBy(item => item.BackupId", range);
    }

    [Fact]
    public void CalendarTypingFiltersImmediatelyAndCancelsPendingIndexReadsOnResetOrNavigation()
    {
        RunSta(() =>
        {
            var model = CreateBareDashboardViewModel(
                new BackupVersionDto { BackupId = "alpha", CreatedUtc = DateTime.UtcNow },
                new BackupVersionDto { BackupId = "beta", CreatedUtc = DateTime.UtcNow });
            using var picker = new GamePickerViewModel();
            picker.SetItems(new[] { new GameStatusDto { PlayniteId = "calendar-game" } }, "calendar-game");
            SetField(model, "gamePicker", picker);
            SetField(model, "currentWorkspace", WorkspaceKind.Saves);
            SetField(model, "saveDetailsState", WorkspaceDataState.Ready);
            SetField(model, "backupHistoryCalendarDay", DateTime.Today);

            model.BackupHistorySearchText = "alp";
            var first = GetField<CancellationTokenSource>(model, "backupSearchRequest").Token;
            Assert.Equal("alpha", model.BackupHistoryView.Cast<BackupVersionDto>().Single().BackupId);
            model.BackupHistorySearchText = "alpine";
            Assert.True(first.IsCancellationRequested);
            var second = GetField<CancellationTokenSource>(model, "backupSearchRequest").Token;
            Assert.False(second.IsCancellationRequested);
            Assert.Empty(model.BackupHistoryView.Cast<BackupVersionDto>());
            Assert.False(model.BackupHistoryHasNoFilterResults);
            Assert.Null(GetField<ReadWaitFeedback?>(model, "backupSearchWait"));

            model.ClearBackupHistoryFiltersCommand.Execute(null);
            Assert.True(second.IsCancellationRequested);
            Assert.Equal(2, model.BackupHistoryView.Cast<BackupVersionDto>().Count());
            SetField(model, "backupHistoryCalendarDay", DateTime.Today);
            model.BackupHistorySearchText = "missing";
            var third = GetField<CancellationTokenSource>(model, "backupSearchRequest").Token;
            model.SaveTabIndex = 1;
            Assert.True(third.IsCancellationRequested);
            model.SaveTabIndex = 0;
            Assert.Contains("按原条件重试", model.BackupHistoryRangeSummary);
            Assert.False(model.BackupHistoryHasNoFilterResults);
            Assert.True(model.SearchAllBackupHistoryCommand.CanExecute(null));
            Assert.Null(GetField<CancellationTokenSource?>(model, "backupSearchRequest"));
            Assert.Null(GetField<ReadWaitFeedback?>(model, "backupSearchWait"));
        });
    }

    [Fact]
    public void CancelledCalendarSearchKeepsDayAvailableForRetryWithoutReportingNoMatches()
    {
        RunSta(() =>
        {
            var model = CreateBareDashboardViewModel(new BackupVersionDto { BackupId = "older", CreatedUtc = DateTime.UtcNow.AddDays(-5) });
            using var picker = new GamePickerViewModel();
            SetField(model, "gamePicker", picker);
            SetField(model, "currentWorkspace", WorkspaceKind.Saves);
            SetField(model, "saveDetailsState", WorkspaceDataState.Ready);
            var day = DateTime.Today;
            Invoke(model, "SelectBackupCalendarDay", day);
            picker.SetItems(new[] { new GameStatusDto { PlayniteId = "calendar-game" } }, "calendar-game");
            Assert.True(model.BackupHistoryCanSearchIndex);
            Assert.True(model.SearchAllBackupHistoryCommand.CanExecute(null));
            Assert.True(model.BackupHistoryHasNoFilterResults);

            var wait = new ReadWaitFeedback(() => { }, TimeSpan.FromMilliseconds(10));
            SetField(model, "backupSearchWait", wait);
            using var request = new CancellationTokenSource();
            wait.Begin("正在查询", "已停止等待", request.Cancel);
            var frame = new DispatcherFrame();
            var guard = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            guard.Tick += (_, _) => frame.Continue = false;
            wait.PropertyChanged += (_, _) => { if (wait.ShowCancel) frame.Continue = false; };
            try { guard.Start(); Dispatcher.PushFrame(frame); }
            finally { guard.Stop(); }
            wait.CancelCommand.Execute(null);
            Assert.True(request.IsCancellationRequested);
            wait.End();
            Assert.Contains("已停止等待", model.BackupHistoryRangeSummary);
            Assert.False(model.BackupHistoryHasNoFilterResults);
            Assert.Equal(day, GetField<DateTime?>(model, "backupHistoryCalendarDay"));
            Assert.True(model.SearchAllBackupHistoryCommand.CanExecute(null));
            model.ClearBackupHistoryRangeCommand.Execute(null);
            Assert.False(model.BackupHistoryCanSearchIndex);
            Assert.False(model.SearchAllBackupHistoryCommand.CanExecute(null));
            Assert.Single(model.BackupHistoryView.Cast<BackupVersionDto>());
        });
    }

    [Fact]
    public void ClearingNoMatchHistoryFiltersRestoresTheCurrentGameListAndSuppressesTransientStates()
    {
        RunSta(() =>
        {
            var older = Backup("older-than-range", DateTime.Now.Date.AddDays(-45).ToUniversalTime());
            var viewModel = CreateBareDashboardViewModel(older);
            SetField(viewModel, "saveDetailsState", WorkspaceDataState.Ready);
            viewModel.BackupHistorySearchText = "no matching version";

            Assert.True(viewModel.BackupHistoryHasActiveFilters);
            Assert.True(viewModel.BackupHistoryHasNoFilterResults);
            Assert.Empty(viewModel.BackupHistoryView.Cast<BackupVersionDto>());

            viewModel.BackupHistoryRange = BackupHistoryDateRange.Last30Days;
            viewModel.BackupHistoryType = viewModel.BackupHistoryTypeOptions.First(option => option.Key != BackupHistoryTypeFilter.All).Key;
            SetField(viewModel, "backupHistoryCalendarDay", DateTime.Now.Date.AddDays(-10));
            Invoke(viewModel, "RefreshBackupHistoryView");
            Assert.True(viewModel.BackupHistoryHasNoFilterResults);
            Assert.True(viewModel.ClearBackupHistoryFiltersCommand.CanExecute(null));

            var resets = 0;
            void CountReset(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs change)
            {
                if (change.Action != System.Collections.Specialized.NotifyCollectionChangedAction.Reset) return;
                Assert.False(viewModel.BackupHistoryHasActiveFilters);
                resets++;
            }
            viewModel.BackupHistoryView.CollectionChanged += CountReset;
            viewModel.ClearBackupHistoryFiltersCommand.Execute(null);
            viewModel.BackupHistoryView.CollectionChanged -= CountReset;

            Assert.Equal(1, resets);
            Assert.False(viewModel.ClearBackupHistoryFiltersCommand.CanExecute(null));
            Assert.Equal(BackupHistoryTypeFilter.All, viewModel.BackupHistoryType);
            Assert.Equal(string.Empty, viewModel.BackupHistorySearchText);
            Assert.Equal(BackupHistoryDateRange.All, viewModel.BackupHistoryRange);
            Assert.Null(GetField<DateTime?>(viewModel, "backupHistoryCalendarDay"));
            Assert.Single(viewModel.Backups);
            Assert.Single(viewModel.BackupHistoryView.Cast<BackupVersionDto>());
            Assert.False(viewModel.BackupHistoryHasActiveFilters);
            Assert.False(viewModel.BackupHistoryHasNoFilterResults);

            viewModel.BackupHistorySearchText = "no matching version";
            SetField(viewModel, "saveDetailsState", WorkspaceDataState.Error);
            Assert.False(viewModel.BackupHistoryHasNoFilterResults);
            SetField(viewModel, "saveDetailsState", WorkspaceDataState.Ready);
            SetField(viewModel, "backupSearchStatus", "正在读取匹配的历史版本…");
            Assert.False(viewModel.BackupHistoryHasNoFilterResults);
            SetField(viewModel, "backupSearchStatus", string.Empty);
            using var request = new CancellationTokenSource();
            SetField(viewModel, "backupSearchRequest", request);
            Assert.False(viewModel.BackupHistoryHasNoFilterResults);
        });
    }

    [Fact]
    public void ProductionSaveHistorySearchFiltersLoadedMetadataAndKeepsMatchingSelection()
    {
        RunSta(() =>
        {
            var selected = Backup("archive-id-Alpha", DateTime.Now.Date.AddHours(10).ToUniversalTime());
            selected.Comment = "manual-checkpoint-alpha";
            selected.SourceDevice = "PLAYER-DESKTOP-01";
            selected.OperatingSystem = "Windows 11";
            var other = Backup("archive-id-Beta", DateTime.Now.Date.AddDays(-1).AddHours(10).ToUniversalTime());
            other.Comment = "weekly snapshot";
            other.SourceDevice = "LAPTOP-02";
            var viewModel = CreateBareDashboardViewModel(selected, other);
            SetField(viewModel, "selectedBackup", selected);
            var submittedText = string.Empty;
            SetField(viewModel, "<SearchAllBackupHistoryCommand>k__BackingField",
                new RelayCommand(_ => submittedText = viewModel.BackupHistorySearchText));

            var view = new SaveCenterView
            {
                DataContext = viewModel,
                Width = 1040,
                Height = 700,
                PreferencePersistenceOverrideForBehaviorTest = () => { }
            };
            var window = new Window
            {
                Width = 1040,
                Height = 700,
                Content = view,
                ShowInTaskbar = false,
                WindowStyle = WindowStyle.None
            };

            try
            {
                window.Show();
                PumpLayout(window);

                var search = FindVisualChildren<TextBox>(view)
                    .Single(control => AutomationProperties.GetName(control) == "搜索存档历史");
                var history = (DataGrid)view.GetType()
                    .GetField("SaveHistoryGrid", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .GetValue(view)!;
                var clear = FindVisualChildren<ButtonBase>(view)
                    .Single(control => AutomationProperties.GetName(control) == "清除存档历史搜索");

                Assert.Equal(2, viewModel.Backups.Count);
                Assert.Equal(2, history.Items.Count);
                Assert.Same(selected, history.SelectedItem);

                search.Text = "player-desktop";
                PumpLayout(window);
                Assert.Equal("player-desktop", viewModel.BackupHistorySearchText);
                Assert.Single(viewModel.BackupHistoryView.Cast<BackupVersionDto>());
                Assert.Same(selected, history.SelectedItem);
                Assert.Same(selected, viewModel.SelectedBackup);
                Assert.Equal(2, viewModel.Backups.Count);

                search.Text = "not-a-match";
                PumpLayout(window);
                Assert.Empty(viewModel.BackupHistoryView.Cast<BackupVersionDto>());
                Assert.Null(history.SelectedItem);
                Assert.Null(viewModel.SelectedBackup);

                var source = PresentationSource.FromVisual(search);
                Assert.NotNull(source);
                var enter = new KeyEventArgs(Keyboard.PrimaryDevice, source!, Environment.TickCount, Key.Enter)
                {
                    RoutedEvent = Keyboard.PreviewKeyDownEvent
                };
                search.RaiseEvent(enter);
                Assert.False(enter.Handled);
                var enterUp = new KeyEventArgs(Keyboard.PrimaryDevice, source!, Environment.TickCount, Key.Enter)
                {
                    RoutedEvent = Keyboard.PreviewKeyUpEvent
                };
                search.RaiseEvent(enterUp);
                PumpLayout(window);
                Assert.False(enterUp.Handled);
                Assert.Equal(string.Empty, submittedText);

                var explicitSearchButton = FindVisualChildren<ButtonBase>(view)
                    .Single(control => control.Content as string == "搜索全部历史");
                InvokeClick(explicitSearchButton);
                PumpLayout(window);
                Assert.Equal("not-a-match", submittedText);

                var escape = new KeyEventArgs(Keyboard.PrimaryDevice, source!, Environment.TickCount, Key.Escape)
                {
                    RoutedEvent = Keyboard.PreviewKeyDownEvent
                };
                search.RaiseEvent(escape);
                PumpLayout(window);
                Assert.True(escape.Handled);
                Assert.Equal(string.Empty, viewModel.BackupHistorySearchText);
                Assert.Equal(2, history.Items.Count);

                search.Text = "archive-id-alpha";
                PumpLayout(window);
                Assert.Single(history.Items.Cast<BackupVersionDto>());
                InvokeClick(clear);
                PumpLayout(window);
                Assert.Equal(string.Empty, viewModel.BackupHistorySearchText);
                Assert.Equal(2, history.Items.Count);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void SaveHistoryImeCompositionKeepsEnterForImeAndRequiresExplicitSearch()
    {
        RunSta(() =>
        {
            var backup = Backup("archive-id-ime", DateTime.UtcNow);
            var viewModel = CreateBareDashboardViewModel(backup);
            SetField(viewModel, "selectedBackup", backup);
            var searchRequests = 0;
            SetField(viewModel, "<SearchAllBackupHistoryCommand>k__BackingField",
                new RelayCommand(_ => searchRequests++));

            var view = new SaveCenterView
            {
                DataContext = viewModel,
                Width = 1040,
                Height = 700,
                PreferencePersistenceOverrideForBehaviorTest = () => { },
                HistorySearchImeCompositionProviderForBehaviorTest = _ => true
            };
            var window = new Window
            {
                Width = 1040,
                Height = 700,
                Content = view,
                ShowInTaskbar = false,
                WindowStyle = WindowStyle.None
            };

            try
            {
                window.Show();
                PumpLayout(window);
                var search = FindVisualChildren<TextBox>(view)
                    .Single(control => AutomationProperties.GetName(control) == "搜索存档历史");
                Keyboard.Focus(search);

                RaiseTextComposition(search, window, TextCompositionManager.PreviewTextInputStartEvent, "zhong");
                RaiseTextComposition(search, window, TextCompositionManager.PreviewTextInputUpdateEvent, "zhongguo", "zhongguo");
                // WPF's IME pre-edit can be visible while Text is still the old value;
                // PreviewTextInput can also report that pre-edit before the candidate is committed.
                var frameworkPreedit = RaiseFrameworkTextComposition(
                    search, TextCompositionManager.PreviewTextInputEvent, "zhongguo", "zhongguo");
                Assert.Equal(-1, frameworkPreedit.CompositionLength);
                Assert.Equal(-1, frameworkPreedit.ResultLength);
                search.Text = "zhongguo";
                PumpLayout(window);

                // The host IME's live candidate state must still protect the first Enter
                // even if its last TextComposition update cleared the managed latch.
                SetField(view, "historySearchCompositionActive", false);
                var compositionEnter = RaisePreviewKey(search, window, Key.Enter);
                Assert.False(compositionEnter.Handled);
                Assert.Equal("zhongguo", search.Text);
                Assert.Equal(0, searchRequests);

                // The result text ends composition; Enter still never steals the IME key path.
                view.HistorySearchImeCompositionProviderForBehaviorTest = _ => false;
                RaiseTextComposition(search, window, TextCompositionManager.PreviewTextInputEvent, "中国");
                search.Text = "中国";
                var imeProcessedEnter = RaisePreviewKey(search, window, Key.ImeProcessed);
                Assert.False(imeProcessedEnter.Handled);
                Assert.Equal(0, searchRequests);

                // TSF can leave the pre-edit text unchanged when Enter closes its candidate.
                // Keep that indistinguishable key sequence away from the search command.
                search.Text = "zhong'guo";
                SetField(view, "historySearchCompositionActive", false);
                var candidateEnterDown = RaisePreviewKey(search, window, Key.Enter);
                Assert.False(candidateEnterDown.Handled);
                var candidateEnterUp = RaisePreviewKeyUp(search, window, Key.Enter);
                Assert.False(candidateEnterUp.Handled);
                Assert.Equal(0, searchRequests);

                search.Text = "中国";
                var plainEnter = RaisePreviewKey(search, window, Key.Enter);
                Assert.False(plainEnter.Handled);
                Assert.False(RaisePreviewKeyUp(search, window, Key.Enter).Handled);
                Assert.Equal(0, searchRequests);

                var explicitSearchButton = FindVisualChildren<ButtonBase>(view)
                    .Single(control => control.Content as string == "搜索全部历史");
                InvokeClick(explicitSearchButton);
                PumpLayout(window);
                Assert.Equal(1, searchRequests);
                Assert.Equal("中国", viewModel.BackupHistorySearchText);

                RaiseTextComposition(search, window, TextCompositionManager.PreviewTextInputStartEvent, "zhong");
                RaiseTextComposition(search, window, TextCompositionManager.PreviewTextInputUpdateEvent, "zhongguo", "zhongguo");
                RaiseFrameworkTextComposition(search, TextCompositionManager.PreviewTextInputEvent, "zhongguo", "zhongguo");
                var compositionEscape = RaisePreviewKey(search, window, Key.Escape);
                Assert.False(compositionEscape.Handled);
                Assert.Equal("中国", search.Text);
                Assert.Equal(1, searchRequests);

                RaiseTextComposition(search, window, TextCompositionManager.PreviewTextInputUpdateEvent, string.Empty, string.Empty);
                var clear = RaisePreviewKey(search, window, Key.Escape);
                Assert.True(clear.Handled);
                Assert.Equal(string.Empty, viewModel.BackupHistorySearchText);
                Assert.Equal(1, searchRequests);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void SaveHistoryImeCompositionStaysActiveWhenResultAndCompositionOverlap()
    {
        var classifier = typeof(SaveCenterView).GetMethod(
            "IsHistorySearchCompositionActive",
            BindingFlags.Static | BindingFlags.NonPublic,
            binder: null,
            types: new[] { typeof(int), typeof(string) },
            modifiers: null);
        Assert.NotNull(classifier);

        // IMM can surface completed text and the candidate composition range together.
        Assert.True((bool)classifier!.Invoke(null, new object[] { 4, string.Empty })!);
        Assert.True((bool)classifier.Invoke(null, new object[] { -1, "zhongguo" })!);
        Assert.False((bool)classifier.Invoke(null, new object[] { -1, string.Empty })!);
    }

    [Fact]
    public void HistoryCountsDistinguishLoadedRowsFromFullSearchAndKeepOriginalDates()
    {
        RunSta(() =>
        {
            var model = CreateBareDashboardViewModel();
            Assert.Equal("全部时间 · 共 0 个版本", model.BackupHistoryRangeSummary);
            SetField(model, "backupHistoryTotalCount", 200);
            model.Backups.Add(Backup("first", DateTime.UtcNow));
            Assert.Equal("全部时间 · 已载入 1/200 个版本", model.BackupHistoryRangeSummary);
            model.BackupHistorySearchText = "不存在";
            Assert.Equal("全部时间 · 搜索“不存在” · 已载入 1/200 个版本，其中匹配 0 个", model.BackupHistoryRangeSummary);
            var day = DateTime.Today.AddDays(-2);
            SetField(model, "backupSearchBounds", ((DateTime?)day.ToUniversalTime(), (DateTime?)day.AddDays(1).ToUniversalTime()));
            SetField(model, "backupSearchPage", new BackupVersionPageDto { TotalCount = 0 });
            Assert.Equal($"本地日期 {day:yyyy-MM-dd} · 搜索“不存在” · 匹配 0 个版本", model.BackupHistoryRangeSummary);
            SetField(model, "backupHistorySearchText", new string('甲', 26) + "🎮长标题");
            Assert.Contains("🎮…", model.BackupHistoryRangeSummary);
        });
    }

    [Fact]
    public void ProductionSaveHistoryRangeAndNavigationControlsFilterRestoreAndSelectVersions()
    {
        RunSta(() =>
        {
            var today = Backup("today", DateTime.Now.Date.AddHours(10).ToUniversalTime());
            var older = Backup("older", DateTime.Now.Date.AddDays(-10).AddHours(10).ToUniversalTime());
            var unknown = Backup("unknown", DateTime.MinValue);
            var viewModel = CreateBareDashboardViewModel(today, older, unknown);
            SetField(viewModel, "selectedBackup", older);

            // This behavior fixture uses an uninitialized Playnite Plugin so debounced
            // column-width persistence must stay in the synthetic host boundary.
            var view = new SaveCenterView
            {
                DataContext = viewModel,
                Width = 1040,
                Height = 700,
                PreferencePersistenceOverrideForBehaviorTest = () => { }
            };
            var window = new Window
            {
                Width = 1040,
                Height = 700,
                Content = view,
                ShowInTaskbar = false,
                WindowStyle = WindowStyle.None
            };

            try
            {
                window.Show();
                PumpLayout(window);

                var range = FindVisualChildren<ComboBox>(view)
                    .Single(control => AutomationProperties.GetName(control) == "历史版本日期范围");
                var history = (DataGrid)view.GetType()
                    .GetField("SaveHistoryGrid", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .GetValue(view)!;
                var clearRange = FindVisualChildren<ButtonBase>(view)
                    .Single(control => AutomationProperties.GetName(control) == "清空历史版本日期范围");
                var jumpRecent = FindVisualChildren<ButtonBase>(view)
                    .Single(control => AutomationProperties.GetName(control) == "跳到最近历史版本");
                var jumpEarlier = FindVisualChildren<ButtonBase>(view)
                    .Single(control => AutomationProperties.GetName(control) == "跳到较早历史版本");

                Assert.Same(viewModel.BackupHistoryView, history.ItemsSource);
                Assert.Equal(3, history.Items.Count);

                range.SelectedItem = BackupHistoryDateRange.Last7Days;
                PumpLayout(window);
                Assert.Equal(BackupHistoryDateRange.Last7Days, viewModel.BackupHistoryRange);
                Assert.Single(history.Items.Cast<BackupVersionDto>());
                Assert.Same(today, history.Items[0]);
                Assert.True(jumpRecent.IsEnabled);
                Assert.True(jumpEarlier.IsEnabled);

                InvokeClick(jumpRecent);
                PumpLayout(window);
                Assert.Same(today, viewModel.SelectedBackup);
                Assert.Contains("已跳到最近版本", viewModel.StatusMessage, StringComparison.Ordinal);

                range.SelectedItem = BackupHistoryDateRange.Yesterday;
                PumpLayout(window);
                Assert.Empty(history.Items.Cast<BackupVersionDto>());
                Assert.False(viewModel.JumpToRecentBackupCommand.CanExecute(null));
                Assert.False(viewModel.JumpToEarlierBackupCommand.CanExecute(null));
                Assert.False(jumpRecent.IsEnabled);
                Assert.False(jumpEarlier.IsEnabled);
                Assert.Null(viewModel.SelectedBackup);

                InvokeClick(clearRange);
                PumpLayout(window);
                Assert.Equal(BackupHistoryDateRange.All, viewModel.BackupHistoryRange);
                Assert.Equal(3, history.Items.Count);
                Assert.False(clearRange.IsEnabled);
                Assert.Equal("全部时间 · 共 3 个版本", viewModel.BackupHistoryRangeSummary);
                var summary = FindVisualChildren<TextBlock>(view)
                    .Single(text => text.Text == viewModel.BackupHistoryRangeSummary);
                Assert.Equal(summary.Text, summary.ToolTip);

                InvokeClick(jumpRecent);
                PumpLayout(window);
                Assert.Same(today, viewModel.SelectedBackup);
                InvokeClick(jumpEarlier);
                PumpLayout(window);
                Assert.Same(older, viewModel.SelectedBackup);
                Assert.Contains("已跳到较早版本", viewModel.StatusMessage, StringComparison.Ordinal);
                Assert.Contains(unknown, history.Items.Cast<BackupVersionDto>());
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static BackupVersionDto Backup(string id, DateTime createdUtc)
        => new BackupVersionDto { BackupId = id, CreatedUtc = createdUtc };

    private static BackupGalleryCardViewModel GalleryCard(DashboardViewModel model, string gameId, string backupId, string title)
        => new BackupGalleryCardViewModel(new BackupCoverGalleryEntryDto
        {
            Backup = new BackupVersionDto { PlayniteId = gameId, BackupId = backupId, Comment = title },
            Cover = new BackupCoverDto()
        }, () => model.ProgressRecapOrderItems.Count < 9);

    private static void AddGalleryCard(DashboardViewModel model, BackupGalleryCardViewModel card)
    {
        card.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(BackupGalleryCardViewModel.IsSelected))
                Invoke(model, "OnBackupGalleryCardSelectionChanged", card);
        };
        model.BackupGalleryItems.Add(card);
    }

    private static DashboardViewModel CreateBareDashboardViewModel(params BackupVersionDto[] backups)
    {
        var settings = new GameSaveCenterSettings();
        var plugin = (GameSaveCenterPlugin)FormatterServices.GetUninitializedObject(typeof(GameSaveCenterPlugin));
        SetField(plugin, "<Settings>k__BackingField", settings);

        var viewModel = (DashboardViewModel)FormatterServices.GetUninitializedObject(typeof(DashboardViewModel));
        SetField(viewModel, "plugin", plugin);
        SetField(viewModel, "commandRefreshScheduled", true);
        SetField(viewModel, "backupHistoryRange", BackupHistoryDateRange.All);
        SetField(viewModel, "backupHistorySearchText", string.Empty);
        SetField(viewModel, "restoreWorkflowSteps", new ObservableCollection<RestoreWorkflowStepState>());
        SetField(viewModel, "restoreWorkflowSummary", "选择一个版本后，按顺序完成四个阶段。");
        SetField(viewModel, "diffPathSearchText", string.Empty);
        SetField(viewModel, "diffPathKindFilter", "全部");
        SetField(viewModel, "diffPathVisibleLimit", 120);
        SetField(viewModel, "<VisibleDiffDirectories>k__BackingField", new BatchObservableCollection<BackupDiffDirectory>());
        SetField(viewModel, "<DiffAddedPaths>k__BackingField", new BatchObservableCollection<string>());
        SetField(viewModel, "<DiffModifiedPaths>k__BackingField", new BatchObservableCollection<string>());
        SetField(viewModel, "<DiffRemovedPaths>k__BackingField", new BatchObservableCollection<string>());
        SetField(viewModel, "<BackupGalleryItems>k__BackingField", new BatchObservableCollection<BackupGalleryCardViewModel>());
        SetField(viewModel, "progressRecapSelectionOrder", new ProgressRecapSelectionOrder());
        SetField(viewModel, "<Backups>k__BackingField", new BatchObservableCollection<BackupVersionDto>(backups));

        Invoke(viewModel, "OnBackupHistoryInitialize");
        return viewModel;
    }

    private static IEnumerable<T> FindVisualChildren<T>(DependencyObject root) where T : DependencyObject
    {
        if (root == null) yield break;
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is T typed) yield return typed;
            foreach (var descendant in FindVisualChildren<T>(child)) yield return descendant;
        }
    }

    private static void InvokeClick(ButtonBase button)
    {
        var onClick = typeof(ButtonBase).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(onClick);
        onClick!.Invoke(button, null);
    }

    private static void Invoke(object target, string methodName, params object?[] arguments)
    {
        var method = target.GetType().GetMethods(BindingFlags.Instance | BindingFlags.NonPublic)
            .SingleOrDefault(candidate => candidate.Name == methodName && candidate.GetParameters().Length == arguments.Length);
        Assert.NotNull(method);
        method!.Invoke(target, arguments);
    }

    private static void SetField(object target, string name, object? value)
    {
        var field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        field!.SetValue(target, value);
    }

    private static T GetField<T>(object target, string name)
    {
        var field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        return (T)field!.GetValue(target)!;
    }

    private static KeyEventArgs RaisePreviewKey(FrameworkElement source, Window host, Key key)
    {
        var args = new KeyEventArgs(
            Keyboard.PrimaryDevice,
            PresentationSource.FromVisual(host)!,
            Environment.TickCount,
            key)
        {
            RoutedEvent = Keyboard.PreviewKeyDownEvent
        };
        source.RaiseEvent(args);
        return args;
    }

    private static KeyEventArgs RaisePreviewKeyUp(FrameworkElement source, Window host, Key key)
    {
        var args = new KeyEventArgs(
            Keyboard.PrimaryDevice,
            PresentationSource.FromVisual(host)!,
            Environment.TickCount,
            key)
        {
            RoutedEvent = Keyboard.PreviewKeyUpEvent
        };
        source.RaiseEvent(args);
        return args;
    }

    private static KeyEventArgs RaiseKeyDown(FrameworkElement source, Window host, Key key)
    {
        var args = new KeyEventArgs(
            Keyboard.PrimaryDevice,
            PresentationSource.FromVisual(host)!,
            Environment.TickCount,
            key)
        {
            RoutedEvent = Keyboard.KeyDownEvent
        };
        source.RaiseEvent(args);
        return args;
    }

    private static KeyEventArgs RaisePreviewKeyDown(FrameworkElement source, Key key)
    {
        var sourceRoot = PresentationSource.FromVisual(source)!;
        var args = new KeyEventArgs(
            Keyboard.PrimaryDevice,
            sourceRoot,
            Environment.TickCount,
            key)
        {
            RoutedEvent = Keyboard.PreviewKeyDownEvent
        };
        source.RaiseEvent(args);
        return args;
    }

    private static KeyEventArgs RaiseKeyUp(FrameworkElement source, Window host, Key key)
    {
        var args = new KeyEventArgs(
            Keyboard.PrimaryDevice,
            PresentationSource.FromVisual(host)!,
            Environment.TickCount,
            key)
        {
            RoutedEvent = Keyboard.KeyUpEvent
        };
        source.RaiseEvent(args);
        return args;
    }

    private static void RaiseTextComposition(FrameworkElement source, Window host, RoutedEvent routedEvent, string text, string? compositionText = null)
    {
        var composition = new TextComposition(InputManager.Current, source, text);
        if (compositionText != null)
        {
            var compositionTextSetter = typeof(TextComposition).GetProperty(nameof(TextComposition.CompositionText))!
                .GetSetMethod(nonPublic: true)!;
            compositionTextSetter.Invoke(composition, new object[] { compositionText });
        }
        var args = new TextCompositionEventArgs(Keyboard.PrimaryDevice, composition)
        {
            RoutedEvent = routedEvent
        };
        source.RaiseEvent(args);
    }

    private static FrameworkTextComposition RaiseFrameworkTextComposition(
        FrameworkElement source,
        RoutedEvent routedEvent,
        string text,
        string? compositionText = null)
    {
        var constructor = typeof(FrameworkTextComposition).GetConstructor(
            BindingFlags.Instance | BindingFlags.NonPublic,
            binder: null,
            types: new[] { typeof(InputManager), typeof(IInputElement), typeof(object) },
            modifiers: null);
        Assert.NotNull(constructor);
        var composition = (FrameworkTextComposition)constructor!.Invoke(new object?[] { InputManager.Current, source, text });
        if (compositionText != null)
        {
            var compositionTextSetter = typeof(TextComposition).GetProperty(nameof(TextComposition.CompositionText))!
                .GetSetMethod(nonPublic: true)!;
            compositionTextSetter.Invoke(composition, new object[] { compositionText });
        }
        var args = new TextCompositionEventArgs(Keyboard.PrimaryDevice, composition)
        {
            RoutedEvent = routedEvent
        };
        source.RaiseEvent(args);
        return composition;
    }

    private static void PumpLayout(Window window)
    {
        window.UpdateLayout();
        Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.Background, new Action(() => { }));
        window.UpdateLayout();
    }

    private static void CaptureCalendarEvidence(
        FrameworkElement view,
        FrameworkElement calendarCard,
        GameSaveCenterThemeMode theme,
        bool highContrast,
        double windowWidth,
        double windowHeight,
        string state)
    {
        var evidenceRoot = Environment.GetEnvironmentVariable("GSC_CALENDAR_EVIDENCE_ROOT");
        if (string.IsNullOrWhiteSpace(evidenceRoot)) return;

        Directory.CreateDirectory(evidenceRoot);
        var themeName = highContrast ? "high-contrast" : theme.ToString().ToLowerInvariant();
        SaveElementEvidence(view, Path.Combine(evidenceRoot, $"calendar-page-{state}-{themeName}-{windowWidth:0}x{windowHeight:0}.png"));

        var historyTableFrame = (FrameworkElement)view.FindName("SaveHistoryTableFrame");
        var historyGrid = (FrameworkElement)view.FindName("SaveHistoryGrid");
        var historyScrollViewer = (ScrollViewer)view.FindName("SaveHistoryPageScrollViewer");
        var calendarToggle = (FrameworkElement)view.FindName("BackupCalendarToggleButton");
        var calendarSpacer = (FrameworkElement)view.FindName("BackupCalendarScrollExtent");
        var historyGridTop = historyGrid.TransformToAncestor(historyTableFrame).Transform(new Point(0, 0)).Y;
        var calendarPanelOrigin = calendarCard.TranslatePoint(new Point(0, 0), historyTableFrame);
        var calendarBoundsInViewport = calendarCard
            .TransformToAncestor(historyScrollViewer)
            .TransformBounds(new Rect(new Point(0, 0), calendarCard.RenderSize));
        var calendarToggleTop = calendarToggle.TranslatePoint(new Point(0, 0), historyScrollViewer).Y;
        var metrics = string.Join("\t", state, themeName,
            $"{windowWidth.ToString("0", CultureInfo.InvariantCulture)}x{windowHeight.ToString("0", CultureInfo.InvariantCulture)}",
            historyTableFrame.ActualWidth.ToString("F1", CultureInfo.InvariantCulture),
            calendarCard.ActualWidth.ToString("F1", CultureInfo.InvariantCulture),
            calendarCard.ActualHeight.ToString("F1", CultureInfo.InvariantCulture),
            historyGridTop.ToString("F1", CultureInfo.InvariantCulture),
            calendarPanelOrigin.X.ToString("F1", CultureInfo.InvariantCulture),
            calendarPanelOrigin.Y.ToString("F1", CultureInfo.InvariantCulture),
            historyScrollViewer.ViewportHeight.ToString("F1", CultureInfo.InvariantCulture),
            calendarBoundsInViewport.Top.ToString("F1", CultureInfo.InvariantCulture),
            calendarBoundsInViewport.Bottom.ToString("F1", CultureInfo.InvariantCulture),
            calendarToggleTop.ToString("F1", CultureInfo.InvariantCulture),
            calendarSpacer.Height.ToString("F1", CultureInfo.InvariantCulture),
            historyScrollViewer.ExtentHeight.ToString("F1", CultureInfo.InvariantCulture),
            historyScrollViewer.ScrollableHeight.ToString("F1", CultureInfo.InvariantCulture),
            historyScrollViewer.VerticalOffset.ToString("F1", CultureInfo.InvariantCulture));
        var metricsPath = Path.Combine(evidenceRoot, "calendar-overlay-layout-metrics.tsv");
        if (!File.Exists(metricsPath))
            File.WriteAllText(metricsPath, "state\ttheme\twindowDip\ttableWidthDip\tcalendarWidthDip\tcalendarHeightDip\thistoryGridTopDip\tcalendarLeftDip\tcalendarTopDip\tviewportHeightDip\tcalendarViewportTopDip\tcalendarViewportBottomDip\ttoggleViewportTopDip\tcalendarSpacerDip\textentHeightDip\tscrollableHeightDip\tpageScrollOffsetDip" + Environment.NewLine);
        File.AppendAllText(metricsPath, metrics + Environment.NewLine);
    }

    private static void SaveElementEvidence(FrameworkElement element, string path)
    {
        var width = (int)Math.Ceiling(element.ActualWidth);
        var height = (int)Math.Ceiling(element.ActualHeight);
        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(element);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var output = File.Create(path);
        encoder.Save(output);
    }

    private static void RunSta(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
                Dispatcher.CurrentDispatcher.InvokeShutdown();
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure != null) throw new Xunit.Sdk.XunitException(failure.ToString());
    }
}
