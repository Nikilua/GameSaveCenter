using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Data;
using GameSaveCenter.Contracts;

namespace GameSaveCenter.Playnite.Converters
{
    public sealed class EnvironmentCheckOrderConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
            => value is IEnumerable<EnvironmentCheckItemDto> items
                ? items.OrderBy(item => item.State switch
                {
                    EnvironmentCheckState.Failed => 0,
                    EnvironmentCheckState.Warning => 1,
                    EnvironmentCheckState.Checking => 2,
                    _ => 3
                }).ToArray()
                : Array.Empty<EnvironmentCheckItemDto>();

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => Binding.DoNothing;
    }
}
