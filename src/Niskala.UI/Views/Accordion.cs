using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Niskala.UI.Services;
using Windows.Foundation;

namespace Niskala.UI.Views;

public sealed partial class Accordion : UserControl
{
    public static readonly DependencyProperty IsExpandedProperty =
        DependencyProperty.Register(nameof(IsExpanded), typeof(bool), typeof(Accordion), new PropertyMetadata(false, OnExpandedChanged));

    private Storyboard? _motion;

    public Accordion()
    {
        Visibility = Visibility.Collapsed;
        IsTabStop = false;
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        SizeChanged += (_, _) => Clip = new RectangleGeometry { Rect = new Rect(0, 0, ActualWidth, ActualHeight) };
    }

    public bool IsExpanded
    {
        get => (bool)GetValue(IsExpandedProperty);
        set => SetValue(IsExpandedProperty, value);
    }

    private static void OnExpandedChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e) => ((Accordion)sender).Slide((bool)e.NewValue);

    private void Slide(bool expanded)
    {
        bool inFlight = _motion is not null;
        bool shown = Visibility == Visibility.Visible;
        double from = shown ? ActualHeight : 0;
        double fade = shown ? Opacity : 0;
        _motion?.Stop();
        _motion = null;

        double natural = NaturalHeight();
        double to = NavMotion.AccordionTarget(expanded, natural);
        TimeSpan duration = NavMotion.Interrupt(inFlight, NavMotion.Remaining(from, to, natural, NavMotion.Accordion, IsLoaded && Motion.Enabled));
        if (duration == TimeSpan.Zero)
        {
            Settle(expanded);
            return;
        }

        Height = from;
        Opacity = fade;
        Visibility = Visibility.Visible;
        Storyboard motion = new Storyboard()
            .Tween(this, nameof(Height), from, to, duration)
            .Tween(this, nameof(Opacity), fade, expanded ? 1 : 0, duration);
        motion.Completed += (_, _) =>
        {
            if (_motion == motion)
            {
                _motion = null;
                motion.Stop();
                Settle(expanded);
            }
        };
        _motion = motion;
        motion.Begin();
    }

    private double NaturalHeight()
    {
        if (Content is not UIElement content)
        {
            return 0;
        }

        content.Measure(new Size(AvailableWidth(), double.PositiveInfinity));
        return content.DesiredSize.Height;
    }

    private double AvailableWidth()
    {
        if (ActualWidth > 0)
        {
            return ActualWidth;
        }

        return Parent is FrameworkElement { ActualWidth: > 0 } parent ? Math.Max(0, parent.ActualWidth - Margin.Left - Margin.Right) : double.PositiveInfinity;
    }

    private void Settle(bool expanded)
    {
        ClearValue(HeightProperty);
        Opacity = 1;
        Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
    }
}
