using Microsoft.Win32;
using Niskala.Interop.Processes;
using Niskala.Scanner.Leftovers;
using Niskala.Tracker.Launching;
using Niskala.Tracker.Logs;
using Niskala.Tracker.Rollback;

namespace Niskala.Tracker.Tests;

public sealed class InstallTrackerShellTests : IDisposable
{
    private readonly string _testKey = $@"Software\NiskalaTests\verb-{Guid.NewGuid():N}";
    private readonly RegistryKey _root;

    public InstallTrackerShellTests() => _root = Registry.CurrentUser.CreateSubKey(_testKey, writable: true);

    public void Dispose()
    {
        _root.Dispose();
        Registry.CurrentUser.DeleteSubKeyTree(_testKey, throwOnMissingSubKey: false);
    }

    [Theory]
    [InlineData(new[] { "--track", @"C:\Downloads\setup.exe" }, @"C:\Downloads\setup.exe")]
    [InlineData(new[] { "--TRACK", "\"C:\\Downloads\\My App.msi\"" }, @"C:\Downloads\My App.msi")]
    [InlineData(new[] { @"--track=C:\Downloads\tool.exe" }, @"C:\Downloads\tool.exe")]
    [InlineData(new[] { "--track" }, null)]
    [InlineData(new[] { "--track", "setup.exe" }, null)]
    [InlineData(new[] { "--track", @"C:\Downloads\readme.txt" }, null)]
    [InlineData(new[] { "--scheduled-optimize" }, null)]
    public void The_track_switch_gives_a_full_installer_path(string[] args, string? expected)
    {
        Assert.Equal(expected, TrackArguments.InstallerFrom(args));
        Assert.Equal(expected is not null, TrackArguments.IsTrackLaunch(args));
    }

    [Fact]
    public void Forwarded_command_lines_split_on_quotes()
    {
        IReadOnlyList<string> parts = TrackArguments.Split("\"C:\\Program Files\\Niskala\\Niskala.exe\" --track \"C:\\Users\\a\\Downloads\\My Setup.exe\"");

        Assert.Equal([@"C:\Program Files\Niskala\Niskala.exe", "--track", @"C:\Users\a\Downloads\My Setup.exe"], parts);
        Assert.Equal(@"C:\Users\a\Downloads\My Setup.exe", TrackArguments.InstallerFrom(parts));
        Assert.Empty(TrackArguments.Split("   "));
    }

    [Fact]
    public void The_explorer_verb_registers_for_exe_and_msi_and_unregisters_cleanly()
    {
        const string Exe = @"C:\Program Files\Niskala Utilities\Niskala.exe";

        ExplorerTrackVerb.Register(_root, Exe, "Track install with Niskala");

        Assert.True(ExplorerTrackVerb.IsRegistered(_root, Exe));
        Assert.False(ExplorerTrackVerb.IsRegistered(_root, @"D:\Other\Niskala.exe"));
        foreach (string fileClass in ExplorerTrackVerb.FileClasses)
        {
            using RegistryKey verb = _root.OpenSubKey(ExplorerTrackVerb.KeyPath(fileClass))!;
            using RegistryKey command = verb.OpenSubKey("command")!;
            Assert.Equal("Track install with Niskala", verb.GetValue(string.Empty));
            Assert.Equal(Exe, verb.GetValue("Icon"));
            Assert.Equal($"\"{Exe}\" --track \"%1\"", command.GetValue(string.Empty));
        }

        ExplorerTrackVerb.Unregister(_root);
        ExplorerTrackVerb.Unregister(_root);

        Assert.False(ExplorerTrackVerb.IsAnyRegistered(_root));
        Assert.False(ExplorerTrackVerb.IsRegistered(_root, Exe));
        using RegistryKey? classes = _root.OpenSubKey(@"Software\Classes\exefile\shell");
        Assert.Empty(classes?.GetSubKeyNames() ?? []);
    }

    [Fact]
    public void Verbs_point_at_the_launcher_beside_the_lib_folder_when_it_exists()
    {
        const string Ui = @"C:\Program Files\Niskala Utilities\lib\Niskala.exe";
        const string Launcher = @"C:\Program Files\Niskala Utilities\Niskala.exe";

        Assert.Equal(Launcher, ExplorerTrackVerb.PreferredExecutable(Ui, p => p == Launcher));
        Assert.Equal(Ui, ExplorerTrackVerb.PreferredExecutable(Ui, _ => false));
        Assert.Equal(@"C:\dev\Niskala.exe", ExplorerTrackVerb.PreferredExecutable(@"C:\dev\Niskala.exe", _ => true));
    }

    [Theory]
    [InlineData(@"C:\Users\a\Downloads\anything.exe", true)]
    [InlineData(@"C:\Users\a\Downloads\Sub\package.msi", true)]
    [InlineData(@"C:\Users\a\Downloads\notes.txt", false)]
    [InlineData(@"C:\Users\a\AppData\Local\Temp\is-ABC.tmp\product-setup.exe", true)]
    [InlineData(@"C:\Users\a\AppData\Local\Temp\7zS1\Installer.exe", true)]
    [InlineData(@"C:\Users\a\AppData\Local\Temp\updater.exe", false)]
    [InlineData(@"C:\Program Files\Tool\setup.exe", false)]
    public void Installers_are_candidates_only_from_downloads_or_named_ones_in_temp(string image, bool expected)
    {
        var roots = new WatchRoots(@"C:\Users\a\Downloads", @"C:\Users\a\AppData\Local\Temp\");

        Assert.Equal(expected, InstallerWatch.IsCandidate(image, roots));
    }

    [Fact]
    public void The_watch_reports_new_installers_once_and_skips_their_children_and_its_own()
    {
        var roots = new WatchRoots(@"C:\Users\a\Downloads", @"C:\Temp");
        var watch = new InstallerWatch(roots, ownProcessId: 1);
        var images = new Dictionary<int, string>
        {
            [10] = @"C:\Users\a\Downloads\old-setup.exe",
            [20] = @"C:\Users\a\Downloads\new-setup.exe",
            [21] = @"C:\Temp\inner-setup.exe",
            [30] = @"C:\Users\a\Downloads\launched.exe",
            [40] = @"C:\Windows\notepad.exe",
        };
        DateTimeOffset now = DateTimeOffset.UnixEpoch;

        IReadOnlyList<InstallerCandidate> first = watch.Next([new(1, "Niskala.exe"), new(10, "old-setup.exe")], images.GetValueOrDefault, now);
        IReadOnlyList<InstallerCandidate> second = watch.Next(
            [new(1, "Niskala.exe"), new(10, "old-setup.exe"), new(20, "new-setup.exe", 5), new(21, "inner-setup.exe", 20), new(30, "launched.exe", 1), new(40, "notepad.exe", 5)],
            images.GetValueOrDefault,
            now);
        IReadOnlyList<InstallerCandidate> third = watch.Next([new(1, "Niskala.exe"), new(20, "new-setup.exe", 5)], images.GetValueOrDefault, now);

        Assert.Empty(first);
        InstallerCandidate found = Assert.Single(second);
        Assert.Equal((20, "new-setup"), (found.ProcessId, found.Name));
        Assert.Empty(third);
    }

    [Fact]
    public void Change_filters_and_search_narrow_the_recorded_changes()
    {
        InstallLog log = Log() with
        {
            Files = [new(@"C:\Apps\Tool", ChangeKind.Created, true), new(@"C:\Apps\Tool\tool.exe", ChangeKind.Created, false), new(@"C:\Windows\win.ini", ChangeKind.Modified, false), new(@"C:\Old\gone.dll", ChangeKind.Deleted, false)],
            Keys = [new(@"HKLM\SOFTWARE\Tool", ChangeKind.Created)],
            Values = [new ValueChange(@"HKCU\Software\Tool", "Theme", ChangeKind.Modified)],
            FirewallRules = [new FirewallRuleChange("Tool inbound", @"C:\Apps\Tool\tool.exe")],
        };
        IReadOnlyList<ChangeEntry> entries = ChangeLogFilter.Entries(log);

        Assert.Equal(7, ChangeLogFilter.Apply(log, ChangeFilter.All, null).Count);
        Assert.Equal(4, ChangeLogFilter.Count(entries, ChangeFilter.Created));
        Assert.Equal([@"C:\Windows\win.ini", @"HKCU\Software\Tool"], ChangeLogFilter.Apply(log, ChangeFilter.Modified, " ").Select(e => e.Path));
        Assert.Equal([@"C:\Old\gone.dll"], ChangeLogFilter.Apply(log, ChangeFilter.Deleted, null).Select(e => e.Path));
        Assert.Equal([ChangeSubject.RegistryKey, ChangeSubject.RegistryValue], ChangeLogFilter.Apply(log, ChangeFilter.Registry, null).Select(e => e.Subject));
        Assert.Equal([@"HKCU\Software\Tool"], ChangeLogFilter.Apply(log, ChangeFilter.All, "theme").Select(e => e.Path));
        Assert.Equal(3, ChangeLogFilter.Apply(log, ChangeFilter.Created, "tool").Count(e => !e.IsRegistry));
        Assert.Empty(ChangeLogFilter.Apply(log, ChangeFilter.Registry, "win.ini"));
    }

    [Fact]
    public void A_tracked_uninstall_adds_scan_finds_the_log_does_not_cover()
    {
        LeftoverItem folder = Item(LeftoverKind.Folder, @"C:\Apps\Tool");
        LeftoverItem key = Item(LeftoverKind.RegistryKey, @"HKLM\SOFTWARE\Tool");
        var plan = new RollbackPlan(Log(), [folder, key], [], [], 0, []);
        LeftoverItem inside = Item(LeftoverKind.File, @"C:\Apps\Tool\cache.db");
        LeftoverItem value = Item(LeftoverKind.RegistryValue, @"HKLM\SOFTWARE\Tool\Settings", "Theme");
        LeftoverItem same = Item(LeftoverKind.Folder, @"c:\apps\tool");
        LeftoverItem extra = Item(LeftoverKind.Folder, @"C:\Users\a\AppData\Roaming\Tool");
        LeftoverItem extraKey = Item(LeftoverKind.RegistryKey, @"HKCU\Software\Tool");
        LeftoverItem lookalike = Item(LeftoverKind.Folder, @"C:\Apps\Toolbox");

        MergedLeftovers merged = TrackedUninstall.Merge(plan, [inside, value, same, extra, extraKey, lookalike]);
        (IReadOnlyList<LeftoverItem> logged, IReadOnlyList<LeftoverItem> scanned) = TrackedUninstall.Split(plan, [key, extra, lookalike]);

        Assert.Equal((2, 3), (merged.FromLog, merged.FromScan));
        Assert.Equal([folder, key, extra, extraKey, lookalike], merged.Items);
        Assert.Equal([key], logged);
        Assert.Equal([extra, lookalike], scanned);
    }

    [Fact]
    public void Tracked_apps_are_the_logs_with_an_app_id_that_were_not_rolled_back()
    {
        InstallLog[] logs =
        [
            Log() with { Id = "1", AppId = "reg:hklm64:Tool" },
            Log() with { Id = "2", AppId = "reg:hkcu:Gone", RolledBackAt = DateTimeOffset.UnixEpoch },
            Log() with { Id = "3", AppId = null },
        ];

        Assert.Equal(["reg:hklm64:Tool"], TrackedApps.Ids(logs));
        Assert.Contains("REG:HKLM64:TOOL", TrackedApps.Ids(logs));
    }

    private static LeftoverItem Item(LeftoverKind kind, string path, string? value = null) => new(kind, path, value, 80, ConfidenceTier.Review, []);

    private static InstallLog Log() => new()
    {
        Format = InstallLog.FormatName,
        SchemaVersion = InstallLogStore.SchemaVersion,
        Id = "log",
        Name = "Tool",
        Installer = @"C:\Users\a\Downloads\tool-setup.exe",
        StartedAt = DateTimeOffset.UnixEpoch,
    };
}
