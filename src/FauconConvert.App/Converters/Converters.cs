using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace FauconConvert.App.Converters;

public sealed class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class InverseBoolToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class InverseBoolConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is bool b && !b;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is bool b && !b;
}

/// <summary>Visible si la valeur liée n'est ni nulle ni une chaîne vide (sert
/// par exemple à n'afficher un message d'erreur que s'il y en a un).</summary>
public sealed class NullToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is null || (value is string s && string.IsNullOrEmpty(s)) ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Pour un bouton radio relié à une valeur d'énumération précise
/// (ConverterParameter) : coché si la valeur liée est égale au paramètre.</summary>
public sealed class EnumToBoolConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is not null && value.Equals(parameter);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? parameter! : Binding.DoNothing;
}

public sealed class InverseNullToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is null || (value is string s && string.IsNullOrEmpty(s)) ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Transforme un pic d'amplitude (0 à 1) en hauteur de barre pour
/// dessiner la forme d'onde.</summary>
public sealed class PeakToHeightConverter : IValueConverter
{
    private const double MaxHeight = 60.0;
    private const double MinHeight = 2.0;

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var amplitude = value is float f ? f : 0f;
        return Math.Max(MinHeight, amplitude * MaxHeight);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Secondes vers « h:mm:ss » (ou « m:ss » en dessous d'une heure) et
/// retour, pour saisir une position dans une vidéo comme dans la version macOS.</summary>
public sealed class SecondsToTimeStringConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var seconds = value is double d ? d : 0.0;
        var time = TimeSpan.FromSeconds(Math.Max(0, seconds));
        return time.Hours > 0
            ? $"{time.Hours}:{time.Minutes:D2}:{time.Seconds:D2}"
            : $"{time.Minutes}:{time.Seconds:D2}";
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not string text || string.IsNullOrWhiteSpace(text))
        {
            return Binding.DoNothing;
        }

        var parts = text.Split(':');
        try
        {
            double seconds = parts.Length switch
            {
                1 => double.Parse(parts[0], CultureInfo.InvariantCulture),
                2 => (double.Parse(parts[0], CultureInfo.InvariantCulture) * 60) +
                     double.Parse(parts[1], CultureInfo.InvariantCulture),
                3 => (double.Parse(parts[0], CultureInfo.InvariantCulture) * 3600) +
                     (double.Parse(parts[1], CultureInfo.InvariantCulture) * 60) +
                     double.Parse(parts[2], CultureInfo.InvariantCulture),
                _ => double.NaN,
            };
            return double.IsNaN(seconds) ? Binding.DoNothing : seconds;
        }
        catch (FormatException)
        {
            return Binding.DoNothing;
        }
    }
}
