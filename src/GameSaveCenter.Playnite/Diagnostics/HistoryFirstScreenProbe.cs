using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace GameSaveCenter.Playnite.Diagnostics
{
    /// <summary>Geometry from the initial viewport, before any scroll-surface capture.</summary>
    internal static class HistoryFirstScreenProbe
    {
        public static void Write(FrameworkElement viewport, string path, string sourceKind, double scale,
            string? scenario = null, string? commit = null)
        {
            var grid = Named<DataGrid>(viewport, "SaveHistoryGrid");
            var inner = grid == null ? null : Descendants<ScrollContentPresenter>(grid).FirstOrDefault(p => p.IsVisible);
            var pageScroll = Named<ScrollViewer>(viewport, "SaveHistoryPageScrollViewer");
            var gridScroll = grid == null ? null : Descendants<ScrollViewer>(grid).FirstOrDefault();
            var rowViewport = inner == null ? VisibleBounds(grid, viewport) : VisibleBounds(inner, viewport);
            var overlay = VisibleBounds(Named<FrameworkElement>(viewport, "SaveHistoryStatePresenter"), viewport);
            var empty = VisibleBounds(Named<FrameworkElement>(viewport, "SaveHistoryEmptyStateSurface"), viewport);
            var noResults = VisibleBounds(Named<FrameworkElement>(viewport, "SaveHistoryNoResultsEmptyState"), viewport);
            var rows = new List<object>();
            double? firstRowTop = null;
            double? firstVisibleTop = null;
            var countFull = 0;
            if (grid != null)
            {
                foreach (var row in Descendants<DataGridRow>(grid).Where(r =>
                    ReferenceEquals(ItemsControl.ItemsControlFromItemContainer(r), grid)).OrderBy(r => r.GetIndex()))
                {
                    if (!row.IsVisible || row.ActualHeight <= 0)
                        continue;

                    var layout = Bounds(row, viewport);
                    if (layout.IsEmpty)
                        continue;
                    var visible = VisibleBounds(row, viewport);
                    visible.Intersect(rowViewport);
                    var obscured = new[] { overlay, empty, noResults }.Any(bounds => Intersects(bounds, visible));
                    var withinViewport = !visible.IsEmpty && visible.Width > 0 && visible.Height > 0;
                    var fullyVisibleVertically = withinViewport && visible.Height >= layout.Height - 0.5 && !obscured;
                    if (row.GetIndex() == 0)
                        firstRowTop = layout.Top;
                    if (withinViewport && !obscured && (!firstVisibleTop.HasValue || visible.Top < firstVisibleTop))
                        firstVisibleTop = visible.Top;
                    if (fullyVisibleVertically)
                        countFull++;
                    rows.Add(new { Index = row.GetIndex(), LayoutDip = Shape(layout), VisibleDip = Shape(visible), FullyVisibleVertically = fullyVisibleVertically, Obscured = obscured });
                }
            }

            var dpi = VisualTreeHelper.GetDpi(viewport);
            UiDiagnosticsExporters.WriteJson(new
            {
                SchemaVersion = 1, SourceKind = sourceKind, Scenario = scenario, Commit = commit,
                Scope = "initial plugin viewport; geometry only, not host or interaction acceptance",
                ViewportDip = new { Width = Round(viewport.ActualWidth), Height = Round(viewport.ActualHeight) },
                DpiScale = new { X = Round(dpi.DpiScaleX), Y = Round(dpi.DpiScaleY) },
                RenderScale = scale,
                HistoryGridPresent = grid != null, HistoryGridVisible = grid?.IsVisible == true,
                HistoryItemCount = grid?.Items.Count, HistorySelectionCount = grid?.SelectedItems.Count,
                InspectorVisible = Named<FrameworkElement>(viewport, "SaveHistoryInspectorFrame")?.IsVisible == true,
                PageVerticalOffset = pageScroll?.VerticalOffset, GridVerticalOffset = gridScroll?.VerticalOffset,
                GridViewDip = Shape(rowViewport), StateOverlayDip = Shape(overlay), EmptyStateDip = Shape(empty),
                FirstDataRowYDip = Round(firstRowTop), FirstDataRowYPx = Round(firstRowTop * scale),
                FirstVisibleDataRowYDip = Round(firstVisibleTop), FirstVisibleDataRowYPx = Round(firstVisibleTop * scale),
                DataViewportAreaShare = rowViewport.IsEmpty || viewport.ActualWidth <= 0 || viewport.ActualHeight <= 0
                    ? 0d : Math.Round(rowViewport.Width * rowViewport.Height / (viewport.ActualWidth * viewport.ActualHeight), 4),
                FirstVisibleDataRowTopRatio = firstVisibleTop.HasValue && viewport.ActualHeight > 0
                    ? Math.Round(firstVisibleTop.Value / viewport.ActualHeight, 4) : (double?)null,
                FullyVisibleDataRows = countFull, Rows = rows
            }, path);
        }

        private static bool Intersects(Rect left, Rect right)
        {
            left.Intersect(right);
            return !left.IsEmpty && left.Width > 0.5 && left.Height > 0.5;
        }

        private static Rect Bounds(FrameworkElement element, FrameworkElement root)
            => Transform(element, root, new Rect(0, 0, element.ActualWidth, element.ActualHeight));

        private static Rect VisibleBounds(FrameworkElement? element, FrameworkElement root)
        {
            if (element == null || !element.IsVisible)
                return Rect.Empty;

            var bounds = Bounds(element, root);
            for (DependencyObject node = element; node != null; node = VisualTreeHelper.GetParent(node))
            {
                if (node is FrameworkElement ancestor)
                {
                    if (ReferenceEquals(ancestor, root) || ancestor.ClipToBounds || ancestor is ScrollContentPresenter)
                        bounds.Intersect(Bounds(ancestor, root));

                    var clip = VisualTreeHelper.GetClip(ancestor);
                    if (clip != null)
                        bounds.Intersect(Transform(ancestor, root, clip.Bounds));
                }

                if (bounds.IsEmpty || ReferenceEquals(node, root))
                    break;
            }
            return bounds;
        }

        private static Rect Transform(Visual element, Visual root, Rect rectangle)
            => rectangle.IsEmpty || ReferenceEquals(element, root)
                ? rectangle
                : element.TransformToAncestor(root).TransformBounds(rectangle);

        private static object? Shape(Rect value) => value.IsEmpty ? null : new
        {
            X = Round(value.X), Y = Round(value.Y), Width = Round(value.Width), Height = Round(value.Height)
        };

        private static double? Round(double? value) => value.HasValue ? Math.Round(value.Value, 2) : (double?)null;

        private static T? Named<T>(DependencyObject root, string name) where T : FrameworkElement
            => Descendants<T>(root).FirstOrDefault(element => element.Name == name);

        private static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
        {
            for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
            {
                var child = VisualTreeHelper.GetChild(root, index);
                if (child is T match)
                    yield return match;
                foreach (var nested in Descendants<T>(child))
                    yield return nested;
            }
        }
    }
}
