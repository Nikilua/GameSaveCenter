using System;
using System.Collections.Specialized;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace GameSaveCenter.Playnite.Infrastructure
{
    // Only attached while the grid is empty. Keep the real columns as the source
    // of truth, including user resizing, hidden columns and restored table views.
    public sealed class EmptyGridExtent : IMultiValueConverter
    {
        public static readonly DependencyProperty OwnerProperty = DependencyProperty.RegisterAttached(
            "Owner", typeof(DataGrid), typeof(EmptyGridExtent), new PropertyMetadata(null, OnOwnerChanged));

        public static DataGrid? GetOwner(DependencyObject target) => (DataGrid?)target.GetValue(OwnerProperty);
        public static void SetOwner(DependencyObject target, DataGrid? value) => target.SetValue(OwnerProperty, value);

        private readonly ItemsPresenter presenter;

        private EmptyGridExtent(ItemsPresenter presenter) => this.presenter = presenter;

        private static void OnOwnerChanged(DependencyObject target, DependencyPropertyChangedEventArgs e)
        {
            var presenter = (ItemsPresenter)target;
            if (BindingOperations.GetMultiBinding(presenter, FrameworkElement.MinWidthProperty)?.Converter is EmptyGridExtent previous
                && e.OldValue is DataGrid oldGrid)
                CollectionChangedEventManager.RemoveHandler(oldGrid.Columns, previous.ColumnsChanged);
            BindingOperations.ClearBinding(presenter, FrameworkElement.MinWidthProperty);
            if (!(e.NewValue is DataGrid grid)) return;
            var extent = new EmptyGridExtent(presenter);
            CollectionChangedEventManager.AddHandler(grid.Columns, extent.ColumnsChanged);
            extent.BindColumns(grid);
        }

        private void ColumnsChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            if (GetOwner(presenter) is DataGrid grid) BindColumns(grid);
        }

        private void BindColumns(DataGrid grid)
        {
            var width = new MultiBinding { Converter = this, Mode = BindingMode.OneWay };
            foreach (var column in grid.Columns)
            {
                width.Bindings.Add(new Binding(nameof(column.ActualWidth)) { Source = column });
                width.Bindings.Add(new Binding(nameof(column.Visibility)) { Source = column });
            }
            presenter.SetBinding(FrameworkElement.MinWidthProperty, width);
        }

        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            double width = 0;
            for (var i = 0; i + 1 < values.Length; i += 2)
                if (values[i] is double actual && values[i + 1] is Visibility.Visible)
                    width += actual;
            return width;
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }
}
