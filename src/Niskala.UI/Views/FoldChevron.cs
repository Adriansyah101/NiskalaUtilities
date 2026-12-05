using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Niskala.UI.Services;

namespace Niskala.UI.Views;

public sealed partial class FoldChevron : UserControl
{
    public const int GlyphCode = 0xE70D;

    public static readonly DependencyProperty IsExpandedProperty =
        DependencyProperty.Register(nameof(IsExpanded), typeof(bool), typeof(FoldChevron), new PropertyMetadata(false, OnExpandedChanged));

    public static readonly DependencyProperty IconSizeProperty =
        DependencyProperty.Register(nameof(IconSize), typeof(double), typeof(FoldChevron), new PropertyMetadata(12d, OnIconSizeChanged));

    private readonly FontIcon _icon;
    private readonly RotateTransform _turn = new();
    private Storyboard? _motion;

    public FoldChevron()
    {
        IsTabStop = false;
        IsHitTestVisible = false;
        VerticalAlignment = VerticalAlignment.Center;
        _icon = new FontIcon
        {
            Glyph = char.ConvertFromUtf32(GlyphCode),
            FontSize = 12,
            RenderTransform = _turn,
            RenderTransformOrigin = new Windows.Foundation.Point(0.5, 0.5),
        };
        Content = _icon;
    }

    public bool IsExpanded
    {
        get => (bool)GetValue(IsExpandedProperty);
        set => SetValue(IsExpandedProperty, value);
    }

    public double IconSize
    {
        get => (double)GetValue(IconSizeProperty);
        set => SetValue(IconSizeProperty, value);
    }

    private static void OnExpandedChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e) => ((FoldChevron)sender).Turn((bool)e.NewValue);

    private static void OnIconSizeChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e) => ((FoldChevron)sender)._icon.FontSize = (double)e.NewValue;

    private void Turn(bool expanded)
    {
        bool inFlight = _motion is not null;
        double from = _turn.Angle;
        _motion?.Stop();
        _motion = null;

        double to = NavMotion.ChevronAngle(expanded);
        TimeSpan duration = NavMotion.Turn(from, expanded, inFlight, IsLoaded && Motion.Enabled);
        if (duration == TimeSpan.Zero)
        {
            _turn.Angle = to;
            return;
        }

        Storyboard motion = new Storyboard().Tween(_turn, nameof(RotateTransform.Angle), from, to, duration);
        motion.Completed += (_, _) =>
        {
            if (_motion == motion)
            {
                _motion = null;
                motion.Stop();
                _turn.Angle = to;
            }
        };
        _turn.Angle = to;
        _motion = motion;
        motion.Begin();
    }
}
