using System.Globalization;
using System.Windows.Data;

namespace FauconConvert.App.Converters;

/// <summary>Vrai si la valeur liée est égale au paramètre (sert à savoir si un
/// élément du menu est l'écran actuellement affiché).</summary>
public sealed class EnumEqualsConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is not null && value.Equals(parameter);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
