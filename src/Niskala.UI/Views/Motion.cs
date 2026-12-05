using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Niskala.UI.Services;
using Windows.UI.ViewManagement;

namespace Niskala.UI.Views;

internal static class Motion
{
    private static readonly UISettings Settings = new();

    public static bool Enabled => Settings.AnimationsEnabled;

    public static void Enter(UIElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        TimeSpan duration = NavMotion.Enter(Enabled);
        if (element.RenderTransform is not TranslateTransform shift)
        {
            shift = new TranslateTransform();
            element.RenderTransform = shift;
        }

        if (duration == TimeSpan.Zero)
        {
            shift.Y = 0;
            element.Opacity = 1;
            return;
        }

        new Storyboard()
            .Tween(element, nameof(UIElement.Opacity), 0, 1, duration)
            .Tween(shift, nameof(TranslateTransform.Y), NavMotion.TabRise, 0, duration)
            .Begin();
    }

    public static Storyboard Tween(this Storyboard storyboard, DependencyObject target, string property, double from, double to, TimeSpan duration)
    {
        var animation = new DoubleAnimation
        {
            From = from,
            To = to,
            Duration = duration,
            EnableDependentAnimation = true,
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        };
        Storyboard.SetTarget(animation, target);
        Storyboard.SetTargetProperty(animation, property);
        storyboard.Children.Add(animation);
        return storyboard;
    }
}
