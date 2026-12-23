using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace GameSaveCenter.Playnite.Settings
{
    /// <summary>Keeps the original field and binding alive when its caption moves above the editor.</summary>
    public sealed class SettingsEditorRow : Panel
    {
        private const double StackedGap = 2;
        internal const double SideBySideGap = 10;
        private const double SideBySideThreshold = 356;
        private bool horizontal;

        protected override Size MeasureOverride(Size availableSize)
        {
            if (InternalChildren.Count != 2)
                return base.MeasureOverride(availableSize);

            var caption = InternalChildren[0];
            var editor = InternalChildren[1];
            var width = availableSize.Width;
            horizontal = CanArrangeHorizontally(width);
            var captionWidth = horizontal ? CaptionWidth(width) : width;
            caption.Measure(new Size(captionWidth, double.PositiveInfinity));
            editor.Measure(new Size(horizontal ? width - captionWidth - SideBySideGap : width, double.PositiveInfinity));
            return new Size(double.IsInfinity(width) ? Math.Max(caption.DesiredSize.Width, editor.DesiredSize.Width) : width,
                horizontal ? Math.Max(caption.DesiredSize.Height, editor.DesiredSize.Height)
                    : caption.DesiredSize.Height + StackedGap + editor.DesiredSize.Height);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            if (InternalChildren.Count != 2)
                return base.ArrangeOverride(finalSize);

            var caption = InternalChildren[0];
            var editor = InternalChildren[1];
            var width = finalSize.Width;
            if (horizontal)
            {
                var captionWidth = CaptionWidth(width);
                var captionY = Math.Max(0, (Math.Min(finalSize.Height, editor.DesiredSize.Height) - caption.DesiredSize.Height) / 2);
                // Keep error text beside its own field rather than centering the whole
                // row against it. Only short captions use the editor's visual baseline.
                caption.Arrange(new Rect(0, Math.Min(8, captionY), captionWidth, caption.DesiredSize.Height));
                editor.Arrange(new Rect(captionWidth + SideBySideGap, 0, Math.Max(0, width - captionWidth - SideBySideGap), finalSize.Height));
            }
            else
            {
                caption.Arrange(new Rect(0, 0, width, caption.DesiredSize.Height));
                var y = caption.DesiredSize.Height + StackedGap;
                editor.Arrange(new Rect(0, y, width, Math.Max(0, finalSize.Height - y)));
            }
            return finalSize;
        }

        internal static bool CanArrangeHorizontally(double width) => !double.IsInfinity(width) && width >= SideBySideThreshold;

        internal static double CaptionWidth(double width) => Math.Min(220, Math.Max(0, width * .38));
    }

    /// <summary>Takes the left-aligned header's measured star slot, capped by its XAML MaxWidth.</summary>
    public sealed class SettingsSearchFieldLayout : Grid
    {
        protected override Size MeasureOverride(Size constraint)
        {
            var desired = base.MeasureOverride(constraint);
            // Do not infer the available column from sibling DesiredSize: those
            // values do not include the full slot budget and change with save state.
            return new Size(double.IsInfinity(constraint.Width) ? desired.Width : constraint.Width, desired.Height);
        }
    }

    /// <summary>Reads actual WPF rule feedback without indexing an empty validation collection.</summary>
    public sealed class SettingsValidationErrorTextConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            // The second binding observes Count: WPF can swap errors inside the same collection
            // by adding the new one before removing the old. Keep the existing first-error priority.
            var errors = values.Length > 0 ? values[0] as IEnumerable<ValidationError> : null;
            return errors?.FirstOrDefault()?.ErrorContent?.ToString() ?? string.Empty;
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
            => targetTypes.Select(_ => Binding.DoNothing).ToArray();
    }
}
