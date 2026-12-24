using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using GameSaveCenter.Playnite.Settings;

namespace GameSaveCenter.Playnite.Infrastructure
{
    /// <summary>
    /// Provides an accessible column picker for a stable DataGrid scope. Only explicitly
    /// hidden optional keys are persisted, so future columns remain visible by default.
    /// Required identity/status columns are always visible.
    /// </summary>
    internal sealed class DataGridColumnVisibilityController : IDisposable
    {
        private readonly DataGrid grid;
        private readonly Button button;
        private readonly string viewKey;
        private readonly GameSaveCenterSettings settings;
        private readonly Action persist;
        private readonly Action? refreshResponsiveLayout;
        private readonly List<ColumnEntry> entries;
        private readonly HashSet<string> requiredKeys;
        private readonly ContextMenu menu;
        private readonly List<MenuItem> columnMenuItems = new List<MenuItem>();
        private MenuItem resetMenuItem = null!;
        private bool settingsPersistenceEnabled = true;
        private bool disposed;

        internal DataGridColumnVisibilityController(
            DataGrid grid,
            Button button,
            string viewKey,
            IEnumerable<string> columnKeys,
            IEnumerable<string> requiredColumnKeys,
            GameSaveCenterSettings settings,
            Action persist,
            Action? refreshResponsiveLayout = null)
        {
            this.grid = grid ?? throw new ArgumentNullException(nameof(grid));
            this.button = button ?? throw new ArgumentNullException(nameof(button));
            this.viewKey = string.IsNullOrWhiteSpace(viewKey)
                ? throw new ArgumentException("View key is required.", nameof(viewKey))
                : viewKey;
            this.settings = settings ?? throw new ArgumentNullException(nameof(settings));
            this.persist = persist ?? throw new ArgumentNullException(nameof(persist));
            this.refreshResponsiveLayout = refreshResponsiveLayout;

            var keys = (columnKeys ?? throw new ArgumentNullException(nameof(columnKeys))).ToArray();
            if (keys.Length != grid.Columns.Count)
                throw new ArgumentException("Column key count must match the DataGrid column count.", nameof(columnKeys));
            if (keys.Any(string.IsNullOrWhiteSpace) || keys.Distinct(StringComparer.Ordinal).Count() != keys.Length)
                throw new ArgumentException("Column keys must be non-empty and unique.", nameof(columnKeys));

            requiredKeys = new HashSet<string>(
                requiredColumnKeys ?? throw new ArgumentNullException(nameof(requiredColumnKeys)),
                StringComparer.Ordinal);
            if (requiredKeys.Count == 0 || requiredKeys.Any(key => !keys.Contains(key, StringComparer.Ordinal)))
                throw new ArgumentException("At least one required key must match a DataGrid column.", nameof(requiredColumnKeys));

            entries = grid.Columns
                .Select((column, index) => new ColumnEntry(keys[index], column, requiredKeys.Contains(keys[index])))
                .ToList();
            menu = CreateMenu();
            // WPF positions keyboard and right-click menus from the owner.
            ContextMenuService.SetPlacement(button, menu.Placement);
            button.ContextMenu = menu;
            button.Click += OnButtonClick;
            menu.Opened += OnMenuOpened;
            menu.Closed += OnMenuClosed;
            DataGridLayoutResetCoordinator.AllLayoutsReset += OnAllLayoutsReset;
            ApplyStoredHiddenColumns();
            RefreshMenuState();
            this.refreshResponsiveLayout?.Invoke();
        }

        internal ContextMenu Menu => menu;

        internal IReadOnlyList<string> CaptureVisibleColumnKeys()
            => entries.Where(entry => entry.Column.Visibility == Visibility.Visible)
                .OrderBy(entry => entry.Column.DisplayIndex)
                .Select(entry => entry.Key)
                .ToArray();

        internal IReadOnlyList<string> CaptureAllColumnKeys()
            => entries.OrderBy(entry => entry.Column.DisplayIndex)
                .Select(entry => entry.Key)
                .ToArray();

        internal void SetSettingsPersistenceEnabled(bool enabled)
        {
            if (disposed) return;
            settingsPersistenceEnabled = enabled;
        }

        internal void ApplyStoredVisibility()
        {
            if (disposed) return;
            foreach (var entry in entries)
                entry.Column.Visibility = Visibility.Visible;
            ApplyStoredHiddenColumns();
            RefreshMenuState();
            refreshResponsiveLayout?.Invoke();
        }

        internal void ApplyVisibleColumnKeys(IEnumerable<string>? visibleColumnKeys)
        {
            if (disposed) return;
            var visible = new HashSet<string>(visibleColumnKeys ?? Array.Empty<string>(), StringComparer.Ordinal);
            var hasKnownOptionalColumn = entries.Any(entry => !entry.IsRequired && visible.Contains(entry.Key));
            var hasUnknownColumn = visible.Any(key => entries.All(entry => !string.Equals(entry.Key, key, StringComparison.Ordinal)));
            if (visible.Count == 0 || (!hasKnownOptionalColumn && hasUnknownColumn))
            {
                // Older views may not contain a visibility list, or every optional key
                // they reference may have been removed/renamed. In that case use the
                // current table defaults instead of hiding every current optional column.
                ApplyStoredVisibility();
                return;
            }

            foreach (var entry in entries)
                entry.Column.Visibility = entry.IsRequired || visible.Contains(entry.Key)
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            if (grid.CurrentColumn != null && grid.CurrentColumn.Visibility != Visibility.Visible)
                MoveCurrentCellToVisibleColumn(grid.CurrentColumn);
            RefreshMenuState();
            refreshResponsiveLayout?.Invoke();
        }

        internal void ResetToDefaults()
        {
            if (disposed) return;
            if (settingsPersistenceEnabled)
                settings.ResetDataGridHiddenColumnKeys(viewKey);
            foreach (var entry in entries)
                entry.Column.Visibility = Visibility.Visible;
            RefreshMenuState();
            refreshResponsiveLayout?.Invoke();
            if (settingsPersistenceEnabled)
                persist();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            menu.IsOpen = false;
            menu.Opened -= OnMenuOpened;
            menu.Closed -= OnMenuClosed;
            button.Click -= OnButtonClick;
            DataGridLayoutResetCoordinator.AllLayoutsReset -= OnAllLayoutsReset;
            if (ReferenceEquals(button.ContextMenu, menu))
            {
                button.ContextMenu = null;
                button.ClearValue(ContextMenuService.PlacementProperty);
            }
            foreach (var item in columnMenuItems)
                item.Click -= OnColumnMenuItemClick;
            resetMenuItem.Click -= OnResetMenuItemClick;
        }

        private ContextMenu CreateMenu()
        {
            var result = new ContextMenu
            {
                Placement = PlacementMode.Bottom,
                PlacementTarget = button,
                StaysOpen = false,
                Opacity = 0,
                RenderTransform = new TranslateTransform(0, -4)
            };
            if (button.TryFindResource("GscColumnPickerContextMenuStyle") is Style menuStyle)
                result.Style = menuStyle;

            var itemStyle = button.TryFindResource("GscColumnPickerMenuItemStyle") as Style;
            var requiredLabels = new List<string>();
            foreach (var entry in entries.OrderBy(item => item.Column.DisplayIndex))
            {
                var label = GetHeaderText(entry.Column, entry.Key);
                var header = entry.IsRequired ? label + "（必要列）" : label;
                var item = new MenuItem
                {
                    Header = header,
                    IsCheckable = true,
                    IsEnabled = !entry.IsRequired,
                    StaysOpenOnClick = true,
                    Tag = entry,
                    Style = itemStyle
                };
                AutomationProperties.SetName(item, header);
                AutomationProperties.SetHelpText(
                    item,
                    entry.IsRequired
                        ? "用于识别对象或状态，始终保持显示。"
                        : "勾选显示此列，取消勾选隐藏此列。新版本增加的列默认显示。");
                if (entry.IsRequired)
                {
                    requiredLabels.Add(label);
                    item.ToolTip = "用于识别对象或状态，始终保持显示。";
                    ToolTipService.SetShowOnDisabled(item, true);
                }
                item.Click += OnColumnMenuItemClick;
                columnMenuItems.Add(item);
                result.Items.Add(item);
            }

            AutomationProperties.SetName(result, "选择显示的列");
            AutomationProperties.SetHelpText(result,
                $"{string.Join("、", requiredLabels)}始终显示。勾选或取消勾选其他列可调整显示内容。");
            result.Items.Add(new Separator());
            resetMenuItem = new MenuItem
            {
                Header = "恢复默认列",
                StaysOpenOnClick = false,
                Style = itemStyle
            };
            AutomationProperties.SetName(resetMenuItem, "恢复默认列显示");
            AutomationProperties.SetHelpText(resetMenuItem, "显示此表格的所有列，并保留各列宽度。");
            resetMenuItem.Click += OnResetMenuItemClick;
            result.Items.Add(resetMenuItem);
            return result;
        }

        private void ApplyStoredHiddenColumns()
        {
            if (!settings.TryGetDataGridHiddenColumnKeys(viewKey, out var hiddenKeys))
                return;

            var hidden = new HashSet<string>(hiddenKeys, StringComparer.Ordinal);
            foreach (var entry in entries)
            {
                entry.Column.Visibility = !entry.IsRequired && hidden.Contains(entry.Key)
                    ? Visibility.Collapsed
                    : Visibility.Visible;
            }
        }

        private void OnButtonClick(object sender, RoutedEventArgs e)
        {
            if (disposed) return;
            RefreshMenuState();
            menu.PlacementTarget = button;
            menu.Placement = PlacementMode.Bottom;
            menu.IsOpen = true;
        }

        private void OnMenuOpened(object? sender, RoutedEventArgs e)
        {
            RefreshMenuState();
            AnimateMenuEntrance();
        }

        private void OnMenuClosed(object? sender, RoutedEventArgs e)
        {
            menu.BeginAnimation(UIElement.OpacityProperty, null);
            menu.Opacity = 0;
            if (menu.RenderTransform is TranslateTransform transform)
            {
                transform.BeginAnimation(TranslateTransform.YProperty, null);
                transform.Y = -4;
            }
        }

        private void AnimateMenuEntrance()
        {
            var transform = menu.RenderTransform as TranslateTransform;
            if (transform == null)
            {
                transform = new TranslateTransform(0, -4);
                menu.RenderTransform = transform;
            }

            var motionEnabled = button.TryFindResource("GscToggleMotionEnabled") is bool enabled && enabled;
            if (!motionEnabled)
            {
                menu.BeginAnimation(UIElement.OpacityProperty, null);
                transform.BeginAnimation(TranslateTransform.YProperty, null);
                menu.Opacity = 1;
                transform.Y = 0;
                return;
            }

            var duration = button.TryFindResource("GscMotionFast") is Duration configuredDuration
                && configuredDuration.HasTimeSpan
                ? configuredDuration.TimeSpan
                : TimeSpan.FromMilliseconds(140);
            var easing = button.TryFindResource("GscMotionEaseOut") as IEasingFunction;

            menu.BeginAnimation(UIElement.OpacityProperty, null);
            transform.BeginAnimation(TranslateTransform.YProperty, null);
            menu.Opacity = 0;
            transform.Y = -4;
            menu.BeginAnimation(
                UIElement.OpacityProperty,
                new DoubleAnimation(0, 1, new Duration(duration)) { EasingFunction = easing });
            transform.BeginAnimation(
                TranslateTransform.YProperty,
                new DoubleAnimation(-4, 0, new Duration(duration)) { EasingFunction = easing });
        }

        private void OnAllLayoutsReset(object? sender, EventArgs e)
        {
            if (disposed) return;
            if (!grid.Dispatcher.CheckAccess())
            {
                grid.Dispatcher.BeginInvoke(new Action(() => OnAllLayoutsReset(sender, e)));
                return;
            }
            ApplyStoredVisibility();
        }

        private void OnColumnMenuItemClick(object sender, RoutedEventArgs e)
        {
            if (disposed || !(sender is MenuItem item) || !(item.Tag is ColumnEntry entry)) return;
            if (entry.IsRequired)
            {
                item.IsChecked = true;
                entry.Column.Visibility = Visibility.Visible;
                refreshResponsiveLayout?.Invoke();
                return;
            }

            entry.Column.Visibility = item.IsChecked ? Visibility.Visible : Visibility.Collapsed;
            MoveCurrentCellToVisibleColumn(entry.Column);
            PersistHiddenColumns();
            RefreshMenuState();
            refreshResponsiveLayout?.Invoke();
        }

        private void OnResetMenuItemClick(object sender, RoutedEventArgs e)
            => ResetToDefaults();

        private void PersistHiddenColumns()
        {
            if (!settingsPersistenceEnabled) return;
            var hiddenKeys = entries
                .Where(entry => !entry.IsRequired && entry.Column.Visibility != Visibility.Visible)
                .OrderBy(entry => entry.Column.DisplayIndex)
                .Select(entry => entry.Key)
                .ToArray();
            settings.SetDataGridHiddenColumnKeys(viewKey, hiddenKeys);
            persist();
        }

        private void RefreshMenuState()
        {
            foreach (var item in columnMenuItems)
            {
                if (!(item.Tag is ColumnEntry entry)) continue;
                item.IsChecked = entry.IsRequired || entry.Column.Visibility == Visibility.Visible;
            }
        }

        private void MoveCurrentCellToVisibleColumn(DataGridColumn hiddenColumn)
        {
            if (!ReferenceEquals(grid.CurrentColumn, hiddenColumn)) return;
            var nextVisible = entries
                .Where(entry => entry.Column.Visibility == Visibility.Visible)
                .OrderBy(entry => entry.Column.DisplayIndex)
                .FirstOrDefault();
            if (nextVisible != null)
                grid.CurrentColumn = nextVisible.Column;
        }

        private static string GetHeaderText(DataGridColumn column, string fallback)
            => column.Header is string header && !string.IsNullOrWhiteSpace(header)
                ? header.Trim()
                : fallback;

        private sealed class ColumnEntry
        {
            internal ColumnEntry(string key, DataGridColumn column, bool isRequired)
            {
                Key = key;
                Column = column;
                IsRequired = isRequired;
            }

            internal string Key { get; }
            internal DataGridColumn Column { get; }
            internal bool IsRequired { get; }
        }
    }
}
