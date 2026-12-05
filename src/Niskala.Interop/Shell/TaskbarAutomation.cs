using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Niskala.Interop.Desktop;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Com;

namespace Niskala.Interop.Shell;

public sealed record TaskbarButton(string Name, string AutomationId, string ClassName, ScreenRect Bounds)
{
    private const string AppIdPrefix = "Appid:";

    public string? AppUserModelId => ParseAppUserModelId(AutomationId);

    public static string? ParseAppUserModelId(string? automationId)
    {
        if (string.IsNullOrWhiteSpace(automationId) || !automationId.StartsWith(AppIdPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        string value = automationId[AppIdPrefix.Length..].Trim();
        return value.Length == 0 ? null : value;
    }
}

public static partial class TaskbarAutomation
{
    private const string PrimaryTaskbarClass = "Shell_TrayWnd";
    private const string SecondaryTaskbarClass = "Shell_SecondaryTrayWnd";
    private const int MaxParentSteps = 4;
    private const int Ok = 0;

    private static readonly Guid AutomationClass = new("ff48dba4-60ef-4201-aa87-54103eef594e");
    private static readonly Guid AutomationInterface = new("30cbe57d-d9d0-452a-ab13-7ac5ac4825ee");
    private static readonly StrategyBasedComWrappers Wrappers = new();

    [ThreadStatic]
    private static IUIAutomation? t_automation;

    public static string PinnedFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft", "Internet Explorer", "Quick Launch", "User Pinned");

    public static IReadOnlyList<string> PinnedShortcutFiles(string pinnedFolder)
    {
        ArgumentNullException.ThrowIfNull(pinnedFolder);
        var files = new List<string>();
        AddShortcuts(files, Path.Combine(pinnedFolder, "TaskBar"), SearchOption.TopDirectoryOnly);
        AddShortcuts(files, Path.Combine(pinnedFolder, "ImplicitAppShortcuts"), SearchOption.AllDirectories);
        return files;
    }

    public static IReadOnlyList<ShortcutTarget> PinnedShortcuts() => ShortcutNative.Read(PinnedShortcutFiles(PinnedFolder));

    private static void AddShortcuts(List<string> files, string folder, SearchOption option)
    {
        try
        {
            if (Directory.Exists(folder))
            {
                files.AddRange(Directory.EnumerateFiles(folder, "*.lnk", option));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    public static bool IsTaskbarClass(string? className) =>
        string.Equals(className, PrimaryTaskbarClass, StringComparison.Ordinal) || string.Equals(className, SecondaryTaskbarClass, StringComparison.Ordinal);

    public static TaskbarButton? ButtonAt(int x, int y)
    {
        nint current = 0;
        IUIAutomationTreeWalker? walker = null;
        try
        {
            IUIAutomation? automation = Automation();
            if (automation is null || automation.ElementFromPoint(new UiaPoint(x, y), out current) != Ok || current == 0)
            {
                return null;
            }

            for (int step = 0; step <= MaxParentSteps; step++)
            {
                TaskbarButton button = Describe(current);
                if (button.AppUserModelId is not null)
                {
                    return button;
                }

                walker ??= automation.GetRawViewWalker(out nint walkerPointer) == Ok && walkerPointer != 0 ? Wrap<IUIAutomationTreeWalker>(walkerPointer) : null;
                if (walker is null || walker.GetParentElement(current, out nint parent) != Ok || parent == 0)
                {
                    return null;
                }

                Marshal.Release(current);
                current = parent;
            }

            return null;
        }
        catch (COMException)
        {
            return null;
        }
        catch (InvalidCastException)
        {
            return null;
        }
        finally
        {
            if (walker is not null)
            {
                ComRelease(walker);
            }

            if (current != 0)
            {
                Marshal.Release(current);
            }
        }
    }

    private static TaskbarButton Describe(nint pointer)
    {
        Marshal.AddRef(pointer);
        var element = Wrap<IUIAutomationElement>(pointer);
        try
        {
            return Describe(element);
        }
        finally
        {
            ComRelease(element);
        }
    }

    private static TaskbarButton Describe(IUIAutomationElement element)
    {
        string name = Text(element.GetCurrentName(out nint value), value);
        string id = Text(element.GetCurrentAutomationId(out value), value);
        string className = Text(element.GetCurrentClassName(out value), value);
        ScreenRect bounds = element.GetCurrentBoundingRectangle(out UiaRect rect) == Ok
            ? new ScreenRect(rect.Left, rect.Top, rect.Right, rect.Bottom)
            : default;
        return new TaskbarButton(name, id, className, bounds);
    }

    private static string Text(int result, nint bstr)
    {
        if (bstr == 0)
        {
            return string.Empty;
        }

        string text = result == Ok ? Marshal.PtrToStringBSTR(bstr) : string.Empty;
        Marshal.FreeBSTR(bstr);
        return text;
    }

    private static unsafe IUIAutomation? Automation()
    {
        if (t_automation is { } existing)
        {
            return existing;
        }

        Guid clsid = AutomationClass;
        Guid iid = AutomationInterface;
        void* pointer;
        HRESULT result = PInvoke.CoCreateInstance(&clsid, null, CLSCTX.CLSCTX_INPROC_SERVER, &iid, &pointer);
        if (result.Failed || pointer is null)
        {
            return null;
        }

        t_automation = Wrap<IUIAutomation>((nint)pointer);
        return t_automation;
    }

    private static T Wrap<T>(nint pointer)
    {
        object wrapper = Wrappers.GetOrCreateObjectForComInstance(pointer, CreateObjectFlags.UniqueInstance);
        Marshal.Release(pointer);
        return (T)wrapper;
    }

    private static void ComRelease(object wrapper)
    {
        if (wrapper is ComObject com)
        {
            com.FinalRelease();
        }
    }
}

[StructLayout(LayoutKind.Explicit, Size = 8)]
internal readonly struct UiaPoint(int x, int y)
{
    [FieldOffset(0)]
    public readonly int X = x;

    [FieldOffset(4)]
    public readonly int Y = y;
}

[StructLayout(LayoutKind.Explicit, Size = 16)]
internal struct UiaRect
{
    [FieldOffset(0)]
    public int Left;

    [FieldOffset(4)]
    public int Top;

    [FieldOffset(8)]
    public int Right;

    [FieldOffset(12)]
    public int Bottom;
}

[GeneratedComInterface]
[Guid("30cbe57d-d9d0-452a-ab13-7ac5ac4825ee")]
internal partial interface IUIAutomation
{
    [PreserveSig]
    int CompareElements(nint first, nint second, out int same);

    [PreserveSig]
    int CompareRuntimeIds(nint first, nint second, out int same);

    [PreserveSig]
    int GetRootElement(out nint root);

    [PreserveSig]
    int ElementFromHandle(nint window, out nint element);

    [PreserveSig]
    int ElementFromPoint(UiaPoint point, out nint element);

    [PreserveSig]
    int GetFocusedElement(out nint element);

    [PreserveSig]
    int GetRootElementBuildCache(nint request, out nint root);

    [PreserveSig]
    int ElementFromHandleBuildCache(nint window, nint request, out nint element);

    [PreserveSig]
    int ElementFromPointBuildCache(UiaPoint point, nint request, out nint element);

    [PreserveSig]
    int GetFocusedElementBuildCache(nint request, out nint element);

    [PreserveSig]
    int CreateTreeWalker(nint condition, out nint walker);

    [PreserveSig]
    int GetControlViewWalker(out nint walker);

    [PreserveSig]
    int GetContentViewWalker(out nint walker);

    [PreserveSig]
    int GetRawViewWalker(out nint walker);
}

[GeneratedComInterface]
[Guid("4042c624-389c-4afc-a630-9df854a541fc")]
internal partial interface IUIAutomationTreeWalker
{
    [PreserveSig]
    int GetParentElement(nint element, out nint parent);
}

[GeneratedComInterface]
[Guid("d22108aa-8ac5-49a5-837b-37bbb3d7591e")]
internal partial interface IUIAutomationElement
{
    [PreserveSig]
    int SetFocus();

    [PreserveSig]
    int GetRuntimeId(out nint runtimeId);

    [PreserveSig]
    int FindFirst(int scope, nint condition, out nint found);

    [PreserveSig]
    int FindAll(int scope, nint condition, out nint found);

    [PreserveSig]
    int FindFirstBuildCache(int scope, nint condition, nint request, out nint found);

    [PreserveSig]
    int FindAllBuildCache(int scope, nint condition, nint request, out nint found);

    [PreserveSig]
    int BuildUpdatedCache(nint request, out nint updated);

    [PreserveSig]
    int GetCurrentPropertyValue(int property, nint value);

    [PreserveSig]
    int GetCurrentPropertyValueEx(int property, int ignoreDefault, nint value);

    [PreserveSig]
    int GetCachedPropertyValue(int property, nint value);

    [PreserveSig]
    int GetCachedPropertyValueEx(int property, int ignoreDefault, nint value);

    [PreserveSig]
    int GetCurrentPatternAs(int pattern, in Guid iid, out nint found);

    [PreserveSig]
    int GetCachedPatternAs(int pattern, in Guid iid, out nint found);

    [PreserveSig]
    int GetCurrentPattern(int pattern, out nint found);

    [PreserveSig]
    int GetCachedPattern(int pattern, out nint found);

    [PreserveSig]
    int GetCachedParent(out nint parent);

    [PreserveSig]
    int GetCachedChildren(out nint children);

    [PreserveSig]
    int GetCurrentProcessId(out int processId);

    [PreserveSig]
    int GetCurrentControlType(out int controlType);

    [PreserveSig]
    int GetCurrentLocalizedControlType(out nint text);

    [PreserveSig]
    int GetCurrentName(out nint text);

    [PreserveSig]
    int GetCurrentAcceleratorKey(out nint text);

    [PreserveSig]
    int GetCurrentAccessKey(out nint text);

    [PreserveSig]
    int GetCurrentHasKeyboardFocus(out int value);

    [PreserveSig]
    int GetCurrentIsKeyboardFocusable(out int value);

    [PreserveSig]
    int GetCurrentIsEnabled(out int value);

    [PreserveSig]
    int GetCurrentAutomationId(out nint text);

    [PreserveSig]
    int GetCurrentClassName(out nint text);

    [PreserveSig]
    int GetCurrentHelpText(out nint text);

    [PreserveSig]
    int GetCurrentCulture(out int culture);

    [PreserveSig]
    int GetCurrentIsControlElement(out int value);

    [PreserveSig]
    int GetCurrentIsContentElement(out int value);

    [PreserveSig]
    int GetCurrentIsPassword(out int value);

    [PreserveSig]
    int GetCurrentNativeWindowHandle(out nint window);

    [PreserveSig]
    int GetCurrentItemType(out nint text);

    [PreserveSig]
    int GetCurrentIsOffscreen(out int value);

    [PreserveSig]
    int GetCurrentOrientation(out int orientation);

    [PreserveSig]
    int GetCurrentFrameworkId(out nint text);

    [PreserveSig]
    int GetCurrentIsRequiredForForm(out int value);

    [PreserveSig]
    int GetCurrentItemStatus(out nint text);

    [PreserveSig]
    int GetCurrentBoundingRectangle(out UiaRect rect);
}
