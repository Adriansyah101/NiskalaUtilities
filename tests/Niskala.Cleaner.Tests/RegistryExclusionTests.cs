using System.Text.Json;
using Niskala.Cleaner.Registry;
using Niskala.Scanner.Leftovers;

namespace Niskala.Cleaner.Tests;

public sealed class RegistryExclusionTests
{
    private static readonly DateTimeOffset Added = new(2026, 12, 4, 9, 30, 0, TimeSpan.Zero);

    private static IntegrityIssue SharedDll(string name) =>
        new(IntegrityIssueKind.SharedDll, LeftoverKind.RegistryValue, @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\SharedDLLs", name, name, "gone");

    private static IntegrityIssue Service(string name) =>
        new(IntegrityIssueKind.ServicePath, LeftoverKind.RegistryKey, $@"HKLM\SYSTEM\CurrentControlSet\Services\{name}", null, @"C:\Old\svc.exe", "gone");

    private static IntegrityIssue Firewall(string name) =>
        new(IntegrityIssueKind.FirewallRule, LeftoverKind.FirewallRule, name, null, @"C:\Old\app.exe", "gone");

    [Fact]
    public void The_store_lives_in_the_niskala_local_app_data_folder()
    {
        Assert.Equal("registry-exclusions.json", RegistryExclusionStore.FileName);
        Assert.Equal(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Niskala", "registry-exclusions.json"),
            RegistryExclusionStore.DefaultFile);
    }

    [Fact]
    public void An_ignored_entry_is_saved_and_filtered_out_of_the_next_scan()
    {
        using var scratch = new ScratchFolder();
        var store = new RegistryExclusionStore(Path.Combine(scratch.Root, "nested", RegistryExclusionStore.FileName));

        Assert.Empty(store.Load());
        Assert.True(store.Add(SharedDll(@"C:\Old\a.dll"), Added));
        Assert.False(store.Add(SharedDll(@"c:\old\A.DLL"), Added));
        Assert.True(store.Add(Service("OldSvc"), Added));

        var reopened = new RegistryExclusionStore(store.File);
        IReadOnlyList<RegistryExclusion> saved = reopened.Load();
        Assert.Equal(2, saved.Count);
        Assert.Equal(Added, saved[0].Added);
        Assert.Equal(@"C:\Old\a.dll", saved[0].Target);

        IntegrityIssue[] scan = [SharedDll(@"C:\Old\a.dll"), SharedDll(@"C:\Old\b.dll"), Service("OldSvc"), Service("Other")];
        Assert.Equal([@"C:\Old\b.dll", @"HKLM\SYSTEM\CurrentControlSet\Services\Other"], RegistryExclusionStore.Without(scan, saved).Select(i => i.ValueName ?? i.Path));
    }

    [Fact]
    public void A_restored_entry_comes_back_and_the_last_one_removes_the_file()
    {
        using var scratch = new ScratchFolder();
        var store = new RegistryExclusionStore(Path.Combine(scratch.Root, RegistryExclusionStore.FileName));
        Assert.True(store.Add(SharedDll(@"C:\Old\a.dll"), Added));
        Assert.True(store.Add(Service("OldSvc"), Added));
        RegistryExclusion[] saved = [.. store.Load()];

        Assert.True(store.Remove(saved[0] with { Path = saved[0].Path.ToUpperInvariant(), Added = DateTimeOffset.MinValue }));
        Assert.False(store.Remove(saved[0]));
        Assert.Equal([saved[1].Path], store.Load().Select(e => e.Path));
        Assert.Equal([SharedDll(@"C:\Old\a.dll")], RegistryExclusionStore.Without([SharedDll(@"C:\Old\a.dll")], store.Load()));

        Assert.True(store.Remove(saved[1]));
        Assert.False(File.Exists(store.File));
        Assert.Empty(store.Load());
    }

    [Fact]
    public void Matching_needs_the_same_check_key_and_value()
    {
        RegistryExclusion exclusion = RegistryExclusion.For(SharedDll(@"C:\Old\a.dll"), Added);

        Assert.True(exclusion.Matches(SharedDll(@"C:\OLD\A.dll")));
        Assert.False(exclusion.Matches(SharedDll(@"C:\Old\b.dll")));
        Assert.False(exclusion.Matches(SharedDll(@"C:\Old\a.dll") with { Kind = IntegrityIssueKind.FileAssociation }));
        Assert.True(RegistryExclusion.For(Service("A"), Added).Matches(Service("A") with { ValueName = string.Empty }));
    }

    [Fact]
    public void The_file_is_camel_case_json_with_named_checks()
    {
        using var scratch = new ScratchFolder();
        var store = new RegistryExclusionStore(Path.Combine(scratch.Root, RegistryExclusionStore.FileName));
        store.Add(Firewall("Old App (TCP-In)"), Added);

        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(store.File));
        JsonElement entry = Assert.Single(document.RootElement.EnumerateArray());
        Assert.Equal("FirewallRule", entry.GetProperty("kind").GetString());
        Assert.Equal("Old App (TCP-In)", entry.GetProperty("path").GetString());
        Assert.Equal(@"C:\Old\app.exe", entry.GetProperty("target").GetString());
        Assert.Empty(Directory.EnumerateFiles(scratch.Root, "*.tmp"));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{ \"kind\": \"SharedDll\" }")]
    [InlineData("[ { \"kind\": \"SharedDll\" }, null, { \"kind\": \"Nope\", \"path\": \"x\" } ]")]
    public void A_damaged_or_half_written_file_reads_as_no_valid_entries(string json)
    {
        using var scratch = new ScratchFolder();
        string file = Path.Combine(scratch.Root, RegistryExclusionStore.FileName);
        File.WriteAllText(file, json);

        Assert.Empty(new RegistryExclusionStore(file).Load());
    }

    [Fact]
    public void Clearing_removes_the_file_and_reports_how_many_were_dropped()
    {
        using var scratch = new ScratchFolder();
        var store = new RegistryExclusionStore(Path.Combine(scratch.Root, RegistryExclusionStore.FileName));
        store.Add(Service("A"), Added);
        store.Add(Service("B"), Added);

        Assert.Equal(2, store.Clear());
        Assert.False(File.Exists(store.File));
        Assert.Equal(0, store.Clear());
    }

    [Theory]
    [InlineData(@"HKLM\SOFTWARE\Classes\CLSID\{1}", @"Computer\HKEY_LOCAL_MACHINE\SOFTWARE\Classes\CLSID\{1}")]
    [InlineData(@"HKCU\Software\Classes\.abc", @"Computer\HKEY_CURRENT_USER\Software\Classes\.abc")]
    [InlineData(@"HKU\S-1-5-21\Software", @"Computer\HKEY_USERS\S-1-5-21\Software")]
    public void Registry_editor_opens_at_the_full_key_name(string path, string expected) =>
        Assert.Equal(expected, RegistryEditorPath.LastKey(new IntegrityIssue(IntegrityIssueKind.ComRegistration, LeftoverKind.RegistryKey, path, null, "x", "gone")));

    [Fact]
    public void Firewall_rules_have_no_registry_key_but_still_copy_their_name()
    {
        Assert.Null(RegistryEditorPath.LastKey(Firewall("Rule")));
        Assert.Null(RegistryEditorPath.LastKey(Service("A") with { Path = @"HKCR\.abc" }));
        Assert.Equal("Rule", RegistryEditorPath.CopyText(Firewall("Rule")));
        Assert.Equal(@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\SharedDLLs\C:\Old\a.dll", RegistryEditorPath.CopyText(SharedDll(@"C:\Old\a.dll")));
        Assert.Equal(@"HKCU\Software\Classes\.abc", RegistryEditorPath.CopyText(new IntegrityIssue(IntegrityIssueKind.FileAssociation, LeftoverKind.RegistryValue, @"HKCU\Software\Classes\.abc", string.Empty, "Gone.1", "gone")));
    }
}
