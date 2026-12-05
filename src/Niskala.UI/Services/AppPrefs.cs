using Microsoft.UI.Xaml;

namespace Niskala.UI.Services;

internal static class AppPrefs
{
    public static UiSettings Current => Application.Current is App app ? app.Settings : new UiSettings();

    public static void Change(Func<UiSettings, UiSettings> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        if (Application.Current is App app && change(app.Settings) is { } next && next != app.Settings)
        {
            app.Update(next);
        }
    }
}
