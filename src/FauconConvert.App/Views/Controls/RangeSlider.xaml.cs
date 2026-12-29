using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace FauconConvert.App.Views.Controls;

/// <summary>Deux poignées sur une frise pour choisir un début et une fin
/// (découper, extraire le son) : plus simple à utiliser que de taper des
/// secondes brutes à la main, comme dans la version macOS.</summary>
public partial class RangeSlider : UserControl
{
    private const double ThumbSize = 20;

    public static readonly DependencyProperty MinimumProperty = DependencyProperty.Register(
        nameof(Minimum), typeof(double), typeof(RangeSlider),
        new FrameworkPropertyMetadata(0.0, OnLayoutAffectingPropertyChanged));

    public double Minimum
    {
        get => (double)GetValue(MinimumProperty);
        set => SetValue(MinimumProperty, value);
    }

    public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register(
        nameof(Maximum), typeof(double), typeof(RangeSlider),
        new FrameworkPropertyMetadata(1.0, OnLayoutAffectingPropertyChanged));

    public double Maximum
    {
        get => (double)GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    public static readonly DependencyProperty RangeStartProperty = DependencyProperty.Register(
        nameof(RangeStart), typeof(double), typeof(RangeSlider),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnLayoutAffectingPropertyChanged));

    public double RangeStart
    {
        get => (double)GetValue(RangeStartProperty);
        set => SetValue(RangeStartProperty, value);
    }

    public static readonly DependencyProperty RangeEndProperty = DependencyProperty.Register(
        nameof(RangeEnd), typeof(double), typeof(RangeSlider),
        new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnLayoutAffectingPropertyChanged));

    public double RangeEnd
    {
        get => (double)GetValue(RangeEndProperty);
        set => SetValue(RangeEndProperty, value);
    }

    public RangeSlider()
    {
        InitializeComponent();
    }

    private static void OnLayoutAffectingPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is RangeSlider slider)
        {
            slider.UpdateLayoutPositions();
        }
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e) => UpdateLayoutPositions();

    private void UpdateLayoutPositions()
    {
        var width = ActualWidth;
        if (width <= 0)
        {
            return;
        }

        TrackBackground.Width = width;

        var startPixel = ValueToPixel(RangeStart, width);
        var endPixel = ValueToPixel(RangeEnd, width);

        Canvas.SetLeft(StartThumb, startPixel - (ThumbSize / 2));
        Canvas.SetLeft(EndThumb, endPixel - (ThumbSize / 2));

        Canvas.SetLeft(SelectedRangeBar, startPixel);
        SelectedRangeBar.Width = Math.Max(0, endPixel - startPixel);
    }

    private double ValueToPixel(double value, double width)
    {
        var range = Maximum - Minimum;
        if (range <= 0)
        {
            return ThumbSize / 2;
        }

        var trackWidth = Math.Max(0, width - ThumbSize);
        var fraction = Math.Clamp((value - Minimum) / range, 0, 1);
        return (ThumbSize / 2) + (fraction * trackWidth);
    }

    private double PixelToValue(double pixel)
    {
        var width = ActualWidth;
        var range = Maximum - Minimum;
        var trackWidth = Math.Max(1, width - ThumbSize);
        var fraction = Math.Clamp((pixel - (ThumbSize / 2)) / trackWidth, 0, 1);
        return Minimum + (fraction * range);
    }

    private void OnStartThumbDragDelta(object sender, DragDeltaEventArgs e)
    {
        var currentPixel = ValueToPixel(RangeStart, ActualWidth) + e.HorizontalChange;
        var newValue = PixelToValue(currentPixel);
        RangeStart = Math.Clamp(newValue, Minimum, RangeEnd);
    }

    private void OnEndThumbDragDelta(object sender, DragDeltaEventArgs e)
    {
        var currentPixel = ValueToPixel(RangeEnd, ActualWidth) + e.HorizontalChange;
        var newValue = PixelToValue(currentPixel);
        RangeEnd = Math.Clamp(newValue, RangeStart, Maximum);
    }
}
