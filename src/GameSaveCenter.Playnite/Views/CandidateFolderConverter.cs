using System;
using System.Globalization;
using System.Windows.Data;

namespace GameSaveCenter.Playnite.Views
{
    // Do not touch the disk for display, including when a volume is not mounted.
    public sealed class CandidateFolderConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (!(value is string raw)) return string.Empty;
            var clean = raw.Replace("\r", string.Empty).Replace("\n", string.Empty);
            var path = clean.TrimEnd('\\', '/');
            var last = Math.Max(path.LastIndexOf('\\'), path.LastIndexOf('/'));
            return last < 0 ? clean : path.Substring(last + 1);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotSupportedException();
    }
}
