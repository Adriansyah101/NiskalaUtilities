using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Niskala.Interop.Com;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Com;
using Windows.Win32.UI.Shell;

namespace Niskala.Interop.Shell;

public sealed record ShortcutTarget(string LinkPath, string? Path, string? Arguments, string? MsiProductCode)
{
    public string? AppUserModelId { get; init; }
}

public static partial class ShortcutNative
{
    private const int GuidBufferLength = 39;
    private const ushort VtLpwstr = 31;
    private const uint AppUserModelIdProperty = 5;

    private static readonly Guid AppUserModelFormat = new("9f4c2855-9f79-4b39-a8d0-e1d42de1d5f3");
    private static readonly Guid PropertyStoreInterface = new("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99");
    private static readonly StrategyBasedComWrappers Wrappers = new();
    private const int PathCapacity = 1024;
    private const int ArgumentsCapacity = 1024;

    public static List<ShortcutTarget> Read(IEnumerable<string> linkPaths)
    {
        ArgumentNullException.ThrowIfNull(linkPaths);
        using ComScope com = ComScope.Enter();
        var targets = new List<ShortcutTarget>();
        foreach (string link in linkPaths)
        {
            if (TryRead(link) is { } target)
            {
                targets.Add(target);
            }
        }

        return targets;
    }

    private static unsafe ShortcutTarget? TryRead(string link)
    {
        char* product = stackalloc char[GuidBufferLength];
        fixed (char* p = link)
        {
            if (PInvoke.MsiGetShortcutTarget(p, product, default, default) == 0)
            {
                return new ShortcutTarget(link, null, null, new string(product));
            }
        }

        IShellLinkW* shellLink = null;
        IPersistFile* file = null;
        try
        {
            if (ShellLink.CreateInstance(out shellLink).Failed || shellLink->QueryInterface(out file).Failed)
            {
                return null;
            }

            fixed (char* p = link)
            {
                file->Load(p, STGM.STGM_READ);
            }

            char* path = stackalloc char[PathCapacity];
            char* arguments = stackalloc char[ArgumentsCapacity];
            *path = '\0';
            *arguments = '\0';
            HRESULT result = shellLink->GetPath(path, PathCapacity, null, 0);
            shellLink->GetArguments(arguments, ArgumentsCapacity);

            string? target = result == HRESULT.S_OK && *path != '\0' ? new string(path) : null;
            string? args = *arguments != '\0' ? new string(arguments) : null;
            return new ShortcutTarget(link, target, args, null) { AppUserModelId = AppUserModelId((nint)shellLink) };
        }
        catch (COMException)
        {
            return null;
        }
        finally
        {
            if (file is not null)
            {
                file->Release();
            }

            if (shellLink is not null)
            {
                shellLink->Release();
            }
        }
    }

    private static string? AppUserModelId(nint shellLink)
    {
        Guid iid = PropertyStoreInterface;
        if (Marshal.QueryInterface(shellLink, in iid, out nint pointer) != 0 || pointer == 0)
        {
            return null;
        }

        var store = (IPropertyStoreSlots)Wrappers.GetOrCreateObjectForComInstance(pointer, CreateObjectFlags.UniqueInstance);
        Marshal.Release(pointer);
        PropVariantRaw value = default;
        try
        {
            var key = new PropertyKeyRaw(AppUserModelFormat, AppUserModelIdProperty);
            if (store.GetValue(in key, out value) != 0 || value.Type != VtLpwstr || value.Pointer == 0)
            {
                return null;
            }

            string? text = Marshal.PtrToStringUni(value.Pointer);
            return string.IsNullOrWhiteSpace(text) ? null : text;
        }
        finally
        {
            _ = PropVariantClear(ref value);
            if ((object)store is ComObject com)
            {
                com.FinalRelease();
            }
        }
    }

    [LibraryImport("ole32.dll")]
    private static partial int PropVariantClear(ref PropVariantRaw value);
}

[StructLayout(LayoutKind.Explicit, Size = 20)]
internal readonly struct PropertyKeyRaw(Guid format, uint id)
{
    [FieldOffset(0)]
    public readonly Guid Format = format;

    [FieldOffset(16)]
    public readonly uint Id = id;
}

[StructLayout(LayoutKind.Explicit, Size = 24)]
internal struct PropVariantRaw
{
    [FieldOffset(0)]
    public ushort Type;

    [FieldOffset(8)]
    public nint Pointer;

    [FieldOffset(16)]
    public nint Extra;
}

[GeneratedComInterface]
[Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99")]
internal partial interface IPropertyStoreSlots
{
    [PreserveSig]
    int GetCount(out uint count);

    [PreserveSig]
    int GetAt(uint index, nint key);

    [PreserveSig]
    int GetValue(in PropertyKeyRaw key, out PropVariantRaw value);
}
