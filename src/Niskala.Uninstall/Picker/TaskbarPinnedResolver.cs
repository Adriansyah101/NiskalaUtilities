using Niskala.Core.Models;
using Niskala.Interop.Desktop;
using Niskala.Interop.Shell;

namespace Niskala.Uninstall.Picker;

public static class TaskbarPinnedResolver
{
    private const char PackageSeparator = '!';

    public static PickerHit Resolve(TaskbarButton button, IReadOnlyList<ShortcutTarget> pins, IReadOnlyList<InstalledApp> apps, Func<Guid, string?> knownFolder)
    {
        ArgumentNullException.ThrowIfNull(button);
        ArgumentNullException.ThrowIfNull(pins);
        ArgumentNullException.ThrowIfNull(apps);
        ArgumentNullException.ThrowIfNull(knownFolder);
        string label = Label(button.Name);
        string? appId = button.AppUserModelId;

        if (PinFor(appId, label, pins) is { } pin)
        {
            PickerHit fromPin = FromShortcut(pin, label, button.Bounds, apps);
            if (fromPin.App is not null || PackageFamily(appId) is null)
            {
                return fromPin;
            }
        }

        if (PackageFamily(appId) is { } family
            && apps.OrderByDescending(a => a.IsVisible).FirstOrDefault(a => a.Package is { } p && p.FamilyName.Equals(family, StringComparison.OrdinalIgnoreCase)) is { } packaged)
        {
            return Hit(label, button.Bounds, null, packaged, PickerMatch.AppUserModelId);
        }

        if (ExecutableFor(appId, knownFolder) is { } image)
        {
            (InstalledApp? owner, PickerMatch match) = WindowPicker.Match(image, null, apps);
            return Hit(label, button.Bounds, image, owner, owner is null ? PickerMatch.None : match);
        }

        return Hit(label, button.Bounds, null, null, PickerMatch.None);
    }

    public static ShortcutTarget? PinFor(string? appUserModelId, string label, IReadOnlyList<ShortcutTarget> pins)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(pins);
        if (appUserModelId is not null
            && pins.FirstOrDefault(p => string.Equals(p.AppUserModelId, appUserModelId, StringComparison.OrdinalIgnoreCase)) is { } byId)
        {
            return byId;
        }

        if (label.Length == 0)
        {
            return null;
        }

        return pins
            .Where(p => !string.IsNullOrEmpty(p.LinkPath) && label.StartsWith(Path.GetFileNameWithoutExtension(p.LinkPath), StringComparison.OrdinalIgnoreCase))
            .MaxBy(p => Path.GetFileNameWithoutExtension(p.LinkPath).Length);
    }

    public static PickerHit FromShortcut(ShortcutTarget pin, string label, ScreenRect bounds, IReadOnlyList<InstalledApp> apps)
    {
        ArgumentNullException.ThrowIfNull(pin);
        ArgumentNullException.ThrowIfNull(apps);
        if (Guid.TryParse(pin.MsiProductCode, out Guid product)
            && apps.OrderByDescending(a => a.IsVisible).FirstOrDefault(a => a.MsiProductCode == product) is { } owner)
        {
            return Hit(label, bounds, pin.Path, owner, PickerMatch.ShortcutProduct) with { ItemPath = pin.LinkPath };
        }

        (InstalledApp? app, PickerMatch match) = WindowPicker.Match(pin.Path, null, apps);
        return Hit(label, bounds, pin.Path, app, match) with { ItemPath = pin.LinkPath };
    }

    public static string? PackageFamily(string? appUserModelId)
    {
        if (string.IsNullOrWhiteSpace(appUserModelId))
        {
            return null;
        }

        int bang = appUserModelId.IndexOf(PackageSeparator, StringComparison.Ordinal);
        return bang > 0 && appUserModelId.IndexOf('_', StringComparison.Ordinal) is > 0 and var underscore && underscore < bang
            ? appUserModelId[..bang]
            : null;
    }

    public static string? ExecutableFor(string? appUserModelId, Func<Guid, string?> knownFolder)
    {
        ArgumentNullException.ThrowIfNull(knownFolder);
        if (string.IsNullOrWhiteSpace(appUserModelId) || !appUserModelId.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return NotifyIconSetting.ExpandPath(appUserModelId, knownFolder);
    }

    public static string Label(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return string.Empty;
        }

        string text = name.Trim();
        int dash = text.LastIndexOf(" - ", StringComparison.Ordinal);
        return dash > 0 && text[(dash + 3)..].Any(char.IsDigit) ? text[..dash].Trim() : text;
    }

    private static PickerHit Hit(string label, ScreenRect bounds, string? image, InstalledApp? app, PickerMatch match) =>
        new(0, label, string.Empty, 0, image, null, app, match) { Kind = PickerTargetKind.TaskbarButton, Bounds = bounds };
}
