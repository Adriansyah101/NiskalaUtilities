using Microsoft.Win32;

namespace Niskala.Tracker.Launching;

public static class ExplorerTrackVerb
{
    public const string VerbName = "NiskalaTrack";

    private const string CommandKey = "command";
    private const string IconValue = "Icon";
    private const string ShieldValue = "HasLUAShield";

    public static IReadOnlyList<string> FileClasses { get; } = ["exefile", "Msi.Package"];

    public static string PreferredExecutable(string processPath, Func<string, bool> exists)
    {
        ArgumentException.ThrowIfNullOrEmpty(processPath);
        ArgumentNullException.ThrowIfNull(exists);
        string? folder = Path.GetDirectoryName(processPath);
        if (folder is not null
            && string.Equals(Path.GetFileName(folder), "lib", StringComparison.OrdinalIgnoreCase)
            && Path.GetDirectoryName(folder) is { } root
            && Path.Combine(root, Path.GetFileName(processPath)) is var launcher
            && exists(launcher))
        {
            return launcher;
        }

        return processPath;
    }

    public static string KeyPath(string fileClass) => $@"Software\Classes\{fileClass}\shell\{VerbName}";

    public static string Command(string executable)
    {
        ArgumentException.ThrowIfNullOrEmpty(executable);
        return $"\"{executable}\" {TrackArguments.Switch} \"%1\"";
    }

    public static void Register(RegistryKey userRoot, string executable, string label)
    {
        ArgumentNullException.ThrowIfNull(userRoot);
        ArgumentException.ThrowIfNullOrEmpty(executable);
        ArgumentException.ThrowIfNullOrEmpty(label);
        foreach (string fileClass in FileClasses)
        {
            using RegistryKey verb = userRoot.CreateSubKey(KeyPath(fileClass), writable: true);
            verb.SetValue(string.Empty, label, RegistryValueKind.String);
            verb.SetValue(IconValue, executable, RegistryValueKind.String);
            verb.SetValue(ShieldValue, string.Empty, RegistryValueKind.String);
            using RegistryKey command = verb.CreateSubKey(CommandKey, writable: true);
            command.SetValue(string.Empty, Command(executable), RegistryValueKind.String);
        }
    }

    public static void Unregister(RegistryKey userRoot)
    {
        ArgumentNullException.ThrowIfNull(userRoot);
        foreach (string fileClass in FileClasses)
        {
            userRoot.DeleteSubKeyTree(KeyPath(fileClass), throwOnMissingSubKey: false);
        }
    }

    public static bool IsRegistered(RegistryKey userRoot, string executable)
    {
        ArgumentNullException.ThrowIfNull(userRoot);
        ArgumentException.ThrowIfNullOrEmpty(executable);
        string expected = Command(executable);
        foreach (string fileClass in FileClasses)
        {
            using RegistryKey? command = userRoot.OpenSubKey($@"{KeyPath(fileClass)}\{CommandKey}");
            if (!string.Equals(command?.GetValue(string.Empty) as string, expected, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    public static bool IsAnyRegistered(RegistryKey userRoot)
    {
        ArgumentNullException.ThrowIfNull(userRoot);
        foreach (string fileClass in FileClasses)
        {
            using RegistryKey? verb = userRoot.OpenSubKey(KeyPath(fileClass));
            if (verb is not null)
            {
                return true;
            }
        }

        return false;
    }
}
