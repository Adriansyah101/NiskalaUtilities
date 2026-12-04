using System.Security;
using Microsoft.Win32;
using Niskala.Cleaner.Rules;

namespace Niskala.Cleaner.Browsers;

public interface IProgramLocator
{
    string? Resolve(ProgramRoot root);

    IReadOnlyList<string> AppPaths(string executable);
}

public sealed class SystemProgramLocator : IProgramLocator
{
    private const string AppPathsKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths";

    private static readonly (RegistryHive Hive, RegistryView View)[] AppPathRoots =
    [
        (RegistryHive.CurrentUser, RegistryView.Default),
        (RegistryHive.LocalMachine, RegistryView.Registry64),
        (RegistryHive.LocalMachine, RegistryView.Registry32),
    ];

    private SystemProgramLocator()
    {
    }

    public static SystemProgramLocator Instance { get; } = new();

    public string? Resolve(ProgramRoot root)
    {
        string path = root switch
        {
            ProgramRoot.ProgramFiles => Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            ProgramRoot.ProgramFilesX86 => Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            _ => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        };
        return path.Length == 0 ? null : Path.TrimEndingDirectorySeparator(path);
    }

    public IReadOnlyList<string> AppPaths(string executable)
    {
        ArgumentException.ThrowIfNullOrEmpty(executable);
        var found = new List<string>();
        foreach ((RegistryHive hive, RegistryView view) in AppPathRoots)
        {
            try
            {
                using RegistryKey root = RegistryKey.OpenBaseKey(hive, view);
                using RegistryKey? key = root.OpenSubKey($@"{AppPathsKey}\{executable}");
                if (key?.GetValue(null) is string { Length: > 0 } value)
                {
                    found.Add(value);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
            {
                continue;
            }
        }

        return found;
    }
}

public static class BrowserPrograms
{
    public const string ApplicationFolder = "Application";

    private const string Executable = ".exe";

    public static IReadOnlySet<string> SharedProcesses(IEnumerable<BrowserDefinition> browsers)
    {
        ArgumentNullException.ThrowIfNull(browsers);
        return browsers
            .DistinctBy(b => b.Id, StringComparer.OrdinalIgnoreCase)
            .SelectMany(b => b.Processes.Distinct(StringComparer.OrdinalIgnoreCase))
            .GroupBy(p => p, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public static IEnumerable<string> Candidates(BrowserDefinition browser, ICleanEnvironment environment, IProgramLocator locator, IReadOnlySet<string>? sharedProcesses = null)
    {
        ArgumentNullException.ThrowIfNull(browser);
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(locator);
        return Enumerate(browser, environment, locator, sharedProcesses ?? new HashSet<string>());
    }

    public static string? Find(BrowserDefinition browser, ICleanEnvironment environment, IProgramLocator locator, IReadOnlySet<string>? sharedProcesses = null)
    {
        foreach (string candidate in Candidates(browser, environment, locator, sharedProcesses))
        {
            if (Path.IsPathFullyQualified(candidate)
                && Path.GetExtension(candidate).Equals(Executable, StringComparison.OrdinalIgnoreCase)
                && File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    public static bool IsInstalled(BrowserDefinition browser, ICleanEnvironment environment, IProgramLocator locator, IReadOnlySet<string>? sharedProcesses = null) =>
        BrowserProfiles.IsInstalled(browser, environment) || Find(browser, environment, locator, sharedProcesses) is not null;

    private static IEnumerable<string> Enumerate(BrowserDefinition browser, ICleanEnvironment environment, IProgramLocator locator, IReadOnlySet<string> sharedProcesses)
    {
        foreach (ProgramLocation location in browser.Programs)
        {
            if (locator.Resolve(location.Root) is { } root)
            {
                yield return Path.Combine(root, location.Path);
            }
        }

        foreach (LocationDefinition data in browser.UserData)
        {
            if (environment.Resolve(data.Root) is { } root && Path.GetDirectoryName(Path.Combine(root, data.Path)) is { Length: > 0 } parent)
            {
                foreach (string process in browser.Processes)
                {
                    yield return Path.Combine(parent, ApplicationFolder, process + Executable);
                }
            }
        }

        foreach (string process in browser.Processes.Where(p => !sharedProcesses.Contains(p)))
        {
            foreach (string registered in locator.AppPaths(process + Executable))
            {
                yield return Environment.ExpandEnvironmentVariables(registered.Trim().Trim('"'));
            }
        }
    }
}
