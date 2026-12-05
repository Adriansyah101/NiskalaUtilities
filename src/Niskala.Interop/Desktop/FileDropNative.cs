using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Niskala.Interop.Desktop;

public static unsafe partial class FileDropNative
{
    private const uint DropFilesMessage = 0x0233;
    private const uint CopyDataMessage = 0x004A;
    private const uint CopyGlobalDataMessage = 0x0049;
    private const uint AllowMessage = 1;
    private const uint QueryCount = 0xFFFFFFFF;
    private const nuint SubclassId = 0x4E44;

    private static Action<IReadOnlyList<string>>? s_dropped;

    public static bool Attach(nint window, Action<IReadOnlyList<string>> dropped)
    {
        ArgumentNullException.ThrowIfNull(dropped);
        if (window == 0)
        {
            return false;
        }

        s_dropped = dropped;
        foreach (uint message in (ReadOnlySpan<uint>)[DropFilesMessage, CopyDataMessage, CopyGlobalDataMessage])
        {
            _ = ChangeWindowMessageFilterEx(window, message, AllowMessage, 0);
        }

        DragAcceptFiles(window, 1);
        return SetWindowSubclass(window, &SubclassProc, SubclassId, 0) != 0;
    }

    public static void Detach(nint window)
    {
        s_dropped = null;
        if (window != 0)
        {
            _ = RemoveWindowSubclass(window, &SubclassProc, SubclassId);
            DragAcceptFiles(window, 0);
        }
    }

    public static IReadOnlyList<string> Files(nint drop)
    {
        uint count = DragQueryFileW(drop, QueryCount, null, 0);
        var files = new List<string>((int)Math.Min(count, 64u));
        for (uint i = 0; i < count; i++)
        {
            uint length = DragQueryFileW(drop, i, null, 0);
            if (length == 0)
            {
                continue;
            }

            char[] buffer = new char[length + 1];
            fixed (char* text = buffer)
            {
                uint copied = DragQueryFileW(drop, i, text, length + 1);
                files.Add(new string(text, 0, (int)copied));
            }
        }

        return files;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint SubclassProc(nint window, uint message, nint wParam, nint lParam, nuint id, nuint data)
    {
        if (message != DropFilesMessage)
        {
            return DefSubclassProc(window, message, wParam, lParam);
        }

        try
        {
            IReadOnlyList<string> files = Files(wParam);
            if (files.Count > 0)
            {
                s_dropped?.Invoke(files);
            }
        }
        finally
        {
            DragFinish(wParam);
        }

        return 0;
    }

    [LibraryImport("user32.dll")]
    private static partial int ChangeWindowMessageFilterEx(nint window, uint message, uint action, nint filterStatus);

    [LibraryImport("shell32.dll")]
    private static partial void DragAcceptFiles(nint window, int accept);

    [LibraryImport("shell32.dll")]
    private static partial uint DragQueryFileW(nint drop, uint index, char* file, uint length);

    [LibraryImport("shell32.dll")]
    private static partial void DragFinish(nint drop);

    [LibraryImport("comctl32.dll")]
    private static partial int SetWindowSubclass(nint window, delegate* unmanaged[Stdcall]<nint, uint, nint, nint, nuint, nuint, nint> procedure, nuint id, nuint data);

    [LibraryImport("comctl32.dll")]
    private static partial int RemoveWindowSubclass(nint window, delegate* unmanaged[Stdcall]<nint, uint, nint, nint, nuint, nuint, nint> procedure, nuint id);

    [LibraryImport("comctl32.dll")]
    private static partial nint DefSubclassProc(nint window, uint message, nint wParam, nint lParam);
}
