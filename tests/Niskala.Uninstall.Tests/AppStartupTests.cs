using Niskala.Core.Models;
using Niskala.Core.Safety;
using Niskala.Guardian.Startup;
using Niskala.Uninstall.Startup;

namespace Niskala.Uninstall.Tests;

public sealed class AppStartupTests
{
    private static readonly StartupLocation Run = new(StartupKind.RunValue, InstallScope.User, false, @"HKCU\Software\Microsoft\Windows\CurrentVersion\Run", "approved");

    [Fact]
    public void Startup_entries_belong_to_the_app_whose_folder_or_icon_holds_their_program()
    {
        InstalledApp chat = App("reg:chat", @"C:\Apps\Chat", null);
        InstalledApp sync = App("reg:sync", null, "\"C:\\Tools\\Sync\\sync.exe\",0");
        InstalledApp quiet = App("reg:quiet", @"C:\Apps\Quiet", null);
        StartupEntry[] entries =
        [
            new(Run, "Chat", "\"C:\\Apps\\Chat\\chat.exe\" --tray", @"C:\Apps\Chat\chat.exe", true, null),
            new(Run, "Chat helper", @"C:\Apps\Chat\bin\helper.exe", @"C:\Apps\Chat\bin\helper.exe", false, DateTimeOffset.UnixEpoch),
            new(Run, "Sync", @"C:\Tools\Sync\sync.exe", @"C:\Tools\Sync\sync.exe", true, null),
            new(Run, "Other", @"C:\Other\other.exe", @"C:\Other\other.exe", true, null),
        ];

        Assert.Equal(["Chat"], AppStartup.EntriesFor(chat, entries).Select(e => e.Name));
        Assert.Equal(["Sync"], AppStartup.EntriesFor(sync, entries).Select(e => e.Name));
        Assert.Empty(AppStartup.EntriesFor(quiet, entries));
        Assert.Equal(["reg:chat", "reg:sync"], AppStartup.AppsWithStartup([chat, sync, quiet], entries).Order(StringComparer.Ordinal));
        Assert.Empty(AppStartup.AppsWithStartup([chat], []));
    }

    [Fact]
    public void A_shared_root_folder_never_claims_every_startup_entry()
    {
        string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        InstalledApp broad = App("reg:broad", programFiles, null);
        StartupEntry entry = new(Run, "Any", Path.Combine(programFiles, @"Vendor\app.exe"), Path.Combine(programFiles, @"Vendor\app.exe"), true, null);

        Assert.Empty(AppStartup.EntriesFor(broad, [entry]));
    }

    private static InstalledApp App(string id, string? location, string? icon) => new()
    {
        Id = id,
        Sources = AppSources.Registry,
        Scope = InstallScope.Machine,
        DisplayName = id,
        InstallLocation = location,
        InstallLocationGuard = location is null ? null : PathVerdict.Allowed,
        DisplayIcon = icon,
    };
}
