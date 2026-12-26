using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace FauconConvert.App.Views.Controls;

/// <summary>Un élément du menu de gauche : icône, texte, et un état « choisi »
/// (fond gris bleuté + trait bleu à gauche, comme dans la charte graphique).</summary>
public partial class NavItemButton : UserControl
{
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(NavItemButton), new PropertyMetadata(string.Empty));

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public static readonly DependencyProperty IconSourceProperty = DependencyProperty.Register(
        nameof(IconSource), typeof(ImageSource), typeof(NavItemButton), new PropertyMetadata(null));

    public ImageSource? IconSource
    {
        get => (ImageSource?)GetValue(IconSourceProperty);
        set => SetValue(IconSourceProperty, value);
    }

    public static readonly DependencyProperty CommandProperty = DependencyProperty.Register(
        nameof(Command), typeof(ICommand), typeof(NavItemButton), new PropertyMetadata(null));

    public ICommand? Command
    {
        get => (ICommand?)GetValue(CommandProperty);
        set => SetValue(CommandProperty, value);
    }

    public static readonly DependencyProperty CommandParameterProperty = DependencyProperty.Register(
        nameof(CommandParameter), typeof(object), typeof(NavItemButton), new PropertyMetadata(null));

    public object? CommandParameter
    {
        get => GetValue(CommandParameterProperty);
        set => SetValue(CommandParameterProperty, value);
    }

    public static readonly DependencyProperty IsSelectedProperty = DependencyProperty.Register(
        nameof(IsSelected), typeof(bool), typeof(NavItemButton),
        new PropertyMetadata(false, OnIsSelectedChanged));

    public bool IsSelected
    {
        get => (bool)GetValue(IsSelectedProperty);
        set => SetValue(IsSelectedProperty, value);
    }

    public NavItemButton()
    {
        InitializeComponent();
    }

    private static void OnIsSelectedChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is NavItemButton control)
        {
            control.ApplySelectedVisual((bool)e.NewValue);
        }
    }

    private void ApplySelectedVisual(bool isSelected)
    {
        if (isSelected)
        {
            BackgroundBorder.Background = (Brush)FindResource("FcMenuSelected");
            LeftBar.Background = (Brush)FindResource("FcBlue");
            TitleText.FontWeight = FontWeights.Bold;
        }
        else
        {
            BackgroundBorder.Background = Brushes.Transparent;
            LeftBar.Background = Brushes.Transparent;
            TitleText.FontWeight = FontWeights.Normal;
        }
    }
}
