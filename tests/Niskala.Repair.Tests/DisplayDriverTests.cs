using System.Buffers.Binary;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Niskala.Core.Models;
using Niskala.Guardian.Journal;
using Niskala.Guardian.Settings;
using Niskala.Interop.Devices;
using Niskala.Repair.Drivers;
using Niskala.Scanner.Leftovers;

namespace Niskala.Repair.Tests;

public sealed class DisplayDriverTests : IDisposable
{
    private const string NvidiaDisplayInf = """
        [Version]
        Signature   = "$Windows NT$"
        Class       = Display
        ClassGUID   = {4d36e968-e325-11ce-bfc1-08002be10318}
        Provider    = %Vendor%
        DriverVer   = 10/01/2026,32.0.15.6614
        CatalogFile = nv_disp.cat

        [Manufacturer]
        %Vendor% = Models, NTamd64.10.0

        [Models.NTamd64.10.0]
        %Board% = Install, PCI\VEN_10DE&DEV_2484
        %Board% = Install, PCI\VEN_10DE&DEV_2484&SUBSYS_00001458

        [Install.Services]
        AddService = nvlddmkm, 0x00000002, Service_Install

        [Strings]
        Vendor = "NVIDIA"
        Board = "Graphics Board"
        """;

    private readonly DirectoryInfo _scratch = Directory.CreateTempSubdirectory("niskala-drivers-");

    public void Dispose() => _scratch.Delete(recursive: true);

    [Theory]
    [InlineData(@"PCI\VEN_10DE&DEV_2484&SUBSYS_00001458", GpuVendor.Nvidia)]
    [InlineData(@"PCI\VEN_1002&DEV_73BF", GpuVendor.Amd)]
    [InlineData(@"PCI\VEN_8086&DEV_A780", GpuVendor.Intel)]
    [InlineData(@"ACPI\VEN_QCOM&DEV_0C36", GpuVendor.Qualcomm)]
    [InlineData(@"PCI\VEN_1022&DEV_1630", GpuVendor.Unknown)]
    [InlineData(@"PCI\VEN_10DEX&DEV_0001", GpuVendor.Unknown)]
    public void Hardware_ids_map_to_their_vendor(string id, GpuVendor expected) => Assert.Equal(expected, GpuVendors.FromHardwareIds([id]));

    [Theory]
    [InlineData("NVIDIA", GpuVendor.Nvidia)]
    [InlineData("Advanced Micro Devices, Inc.", GpuVendor.Amd)]
    [InlineData("ATI Technologies Inc.", GpuVendor.Amd)]
    [InlineData("Intel Corporation", GpuVendor.Intel)]
    [InlineData("Qualcomm Technologies, Inc.", GpuVendor.Qualcomm)]
    [InlineData("Contoso Laptops", GpuVendor.Unknown)]
    [InlineData(null, GpuVendor.Unknown)]
    public void Providers_map_to_their_vendor(string? provider, GpuVendor expected) => Assert.Equal(expected, GpuVendors.FromProvider(provider));

    [Fact]
    public void All_gpus_covers_every_known_vendor_and_single_choices_one()
    {
        Assert.Equal(GpuVendors.Known, GpuVendors.Of(VendorChoice.All));
        Assert.Equal([GpuVendor.Amd], GpuVendors.Of(VendorChoice.Amd));
        Assert.Equal(VendorChoice.Qualcomm, GpuVendors.ChoiceFor(GpuVendor.Qualcomm));
        Assert.Equal(VendorChoice.All, GpuVendors.ChoiceFor(GpuVendor.Unknown));
    }

    [Fact]
    public void The_active_vendor_is_picked_unless_a_remembered_one_is_still_present()
    {
        DisplayAdapter intel = Adapter(1, GpuVendor.Intel) with { InfName = "oem12.inf" };
        DisplayAdapter nvidia = Adapter(2, GpuVendor.Nvidia) with { InfName = "oem40.inf" };
        DisplayAdapter bare = Adapter(1, GpuVendor.Amd);

        Assert.Equal(VendorChoice.Intel, GpuVendors.Preferred([intel, nvidia], null));
        Assert.Equal(VendorChoice.Nvidia, GpuVendors.Preferred([intel, nvidia], VendorChoice.Nvidia));
        Assert.Equal(VendorChoice.Intel, GpuVendors.Preferred([intel, nvidia], VendorChoice.Amd));
        Assert.Equal(VendorChoice.Amd, GpuVendors.Preferred([bare], null));
        Assert.Equal(VendorChoice.All, GpuVendors.Preferred([], null));
        Assert.Equal(VendorChoice.All, GpuVendors.Preferred([intel], VendorChoice.All));
    }

    [Fact]
    public void Adapters_are_read_from_devices_and_their_driver_keys()
    {
        var system = new FakeDisplay
        {
            Adapters =
            [
                new DeviceRecord(@"PCI\VEN_10DE&DEV_2484\4&1", "Graphics Board", "NVIDIA", [@"PCI\VEN_10DE&DEV_2484&SUBSYS_00001458"], @"{4d36e968-e325-11ce-bfc1-08002be10318}\0001", true),
                new DeviceRecord(@"PCI\VEN_8086&DEV_A780\3&2", null, "Intel", [@"PCI\VEN_8086&DEV_A780"], null, true),
            ],
            Values =
            {
                [@"{4d36e968-e325-11ce-bfc1-08002be10318}\0001"] = new DriverKeyValues("Board Driver", "32.0.15.6614", "oem40.inf", "Section001", "NVIDIA", @"pci\ven_10de&dev_2484", "94.04.71.00.0f"),
            },
        };

        IReadOnlyList<DisplayAdapter> adapters = DisplayAdapterScanner.Scan(system);

        Assert.Equal(2, adapters.Count);
        DisplayAdapter first = adapters[0];
        Assert.Equal((1, "Graphics Board", GpuVendor.Nvidia), (first.Number, first.Name, first.Vendor));
        Assert.Equal(@"pci\ven_10de&dev_2484", first.DeviceId);
        Assert.Equal(("94.04.71.00.0f", "32.0.15.6614", "oem40.inf", "Section001"), (first.Bios, first.DriverVersion, first.InfName, first.InfSection));
        Assert.True(first.HasDriver);
        Assert.Equal((2, GpuVendor.Intel, @"PCI\VEN_8086&DEV_A780\3&2"), (adapters[1].Number, adapters[1].Vendor, adapters[1].Name));
        Assert.False(adapters[1].HasDriver);
    }

    [Fact]
    public void Bios_strings_decode_from_text_lists_and_utf16_bytes()
    {
        Assert.Equal("Version 1.2", DisplayAdapterScanner.DecodeBios(Encoding.Unicode.GetBytes("Version 1.2\0")));
        Assert.Equal("A B", DisplayAdapterScanner.DecodeBios(new[] { "A", "B" }));
        Assert.Null(DisplayAdapterScanner.DecodeBios("  \0 "));
        Assert.Null(DisplayAdapterScanner.DecodeBios(42));
    }

    [Fact]
    public void System_summary_names_windows_11_by_build_and_flags_safe_mode()
    {
        var summary = new SystemSummary(10, 26100, "24H2", WindowsArchitecture.X64, BootMode.SafeMinimal);

        Assert.Equal("Windows 11", summary.WindowsName);
        Assert.Equal("Windows 10", (summary with { Build = 19045 }).WindowsName);
        Assert.True(summary.IsSafeMode);
        Assert.False((summary with { BootMode = BootMode.Normal }).IsSafeMode);
    }

    [Fact]
    public void An_inf_gives_its_class_provider_version_hardware_ids_and_services()
    {
        DriverPackage package = InfReader.Read("oem40.inf", @"C:\Windows\INF\oem40.inf", new StringReader(NvidiaDisplayInf));

        Assert.Equal("Display", package.Class);
        Assert.Equal(DriverClasses.Display, package.ClassGuid);
        Assert.Equal("NVIDIA", package.Provider);
        Assert.Equal("32.0.15.6614", package.Version);
        Assert.Contains(@"PCI\VEN_10DE&DEV_2484", package.HardwareIds, StringComparer.OrdinalIgnoreCase);
        Assert.Contains("nvlddmkm", package.Services, StringComparer.OrdinalIgnoreCase);
        Assert.Equal(PackageRole.Display, DriverClasses.Classify(package, GpuVendor.Nvidia));
        Assert.Equal(PackageRole.Unrelated, DriverClasses.Classify(package, GpuVendor.Amd));
    }

    [Fact]
    public void Driver_store_packages_get_their_role_per_vendor()
    {
        DriverPackage oemExtension = Package("oem5.inf", DriverClasses.Extension, "Contoso Laptops", @"PCI\VEN_8086&DEV_A780");
        DriverPackage vendorExtension = Package("oem6.inf", DriverClasses.Extension, "Intel Corporation", @"PCI\VEN_8086&DEV_A780");
        DriverPackage component = Package("oem7.inf", DriverClasses.SoftwareComponent, "Intel Corporation", @"SWC\VEN_8086&AID_0001");
        DriverPackage npu = Package("oem8.inf", DriverClasses.ComputeAccelerator, "Intel Corporation", @"PCI\VEN_8086&DEV_7D1D");
        DriverPackage pciFilter = Package("oem9.inf", Guid.NewGuid(), "Advanced Micro Devices, Inc.", @"ACPI\PNP0A08") with { Services = ["amdkmpfd"] };
        DriverPackage audioBus = Package("oem10.inf", Guid.NewGuid(), "Advanced Micro Devices, Inc.", @"PCI\VEN_1002&DEV_AB28") with { Services = ["AMDKMAFD"] };

        Assert.Equal(PackageRole.OemExtension, DriverClasses.Classify(oemExtension, GpuVendor.Intel));
        Assert.Equal(PackageRole.VendorComponent, DriverClasses.Classify(vendorExtension, GpuVendor.Intel));
        Assert.Equal(PackageRole.VendorComponent, DriverClasses.Classify(component, GpuVendor.Intel));
        Assert.Equal(PackageRole.Npu, DriverClasses.Classify(npu, GpuVendor.Intel));
        Assert.Equal(PackageRole.PciFilter, DriverClasses.Classify(pciFilter, GpuVendor.Amd));
        Assert.Equal(PackageRole.AudioBus, DriverClasses.Classify(audioBus, GpuVendor.Amd));
        Assert.Equal(PackageRole.Unrelated, DriverClasses.Classify(pciFilter, GpuVendor.Nvidia));
    }

    [Fact]
    public void Recommended_options_keep_profiles_scaling_and_oem_extensions()
    {
        DriverCleanOptions options = DriverCleanOptions.Recommended;

        Assert.True(options.RemoveMonitors && options.CreateRestorePoint && options.RemoveVulkanRuntime && options.AmdPciFilter);
        Assert.False(options.ResetDisplayScaling || options.KeepNvidiaProfiles || options.IntelOemExtensions || options.QualcommOemExtensions || options.RememberLastGpu);
        Assert.False(options.RemovesOemExtensions(GpuVendor.Intel));
        Assert.True(options.RemovesNpu(GpuVendor.Qualcomm));
        Assert.True(options.RemovesStorePanel(GpuVendor.Nvidia));
        Assert.Equal(VendorChoice.Amd, (options with { LastChoice = VendorChoice.Amd, NvidiaPhysX = false }).Reset().LastChoice);
        Assert.True((options with { NvidiaPhysX = false }).Reset().NvidiaPhysX);
    }

    [Fact]
    public void Every_option_sits_on_one_tab_and_expert_options_are_off_by_default()
    {
        Assert.Equal(DriverOptionTable.All.Count, Enum.GetValues<OptionTab>().Sum(t => DriverOptionTable.In(t).Count));
        Assert.All(DriverOptionTable.All.Where(DriverOptionTable.IsExpert), o => Assert.False(DriverOptionTable.Get(DriverCleanOptions.Recommended, o)));
        Assert.Equal(OptionTab.Intel, DriverOptionTable.TabOf(DriverOption.IntelOemExtensions));
        Assert.Equal(OptionTab.Qualcomm, DriverOptionTable.TabOf(DriverOption.QualcommNpu));
        Assert.Equal(DriverOption.RemoveMonitors, DriverOptionTable.ParentOf(DriverOption.ResetDisplayScaling));
        foreach (DriverOption option in DriverOptionTable.All)
        {
            bool flipped = !DriverOptionTable.Get(DriverCleanOptions.Recommended, option);
            Assert.Equal(flipped, DriverOptionTable.Get(DriverOptionTable.With(DriverCleanOptions.Recommended, option, flipped), option));
        }
    }

    [Fact]
    public void Turning_monitors_off_also_turns_scaling_reset_off()
    {
        DriverCleanOptions scaling = DriverOptionTable.With(DriverCleanOptions.Recommended, DriverOption.ResetDisplayScaling, true);

        DriverCleanOptions off = DriverOptionTable.With(scaling, DriverOption.RemoveMonitors, false);

        Assert.True(scaling.ResetDisplayScaling);
        Assert.False(off.ResetDisplayScaling);
    }

    [Fact]
    public void Options_survive_a_save_and_a_broken_file_falls_back_to_recommended()
    {
        string path = Path.Combine(_scratch.FullName, DriverOptionsStore.FileName);
        var store = new DriverOptionsStore(path);
        DriverCleanOptions custom = DriverCleanOptions.Recommended with { NvidiaPhysX = false, IntelOemExtensions = true, LastChoice = VendorChoice.Intel };

        store.Save(custom);
        DriverCleanOptions loaded = store.Load();
        File.WriteAllText(path, "{ not json");

        Assert.Equal(custom, loaded);
        Assert.Equal(DriverCleanOptions.Recommended, store.Load());
    }

    [Fact]
    public void Nvidia_plan_takes_its_packages_folders_and_keeps_what_options_keep()
    {
        var files = new FakeFiles();
        DriverPaths paths = Paths();
        files.Add(Path.Combine(paths.SystemDrive, "NVIDIA"));
        files.Add(Path.Combine(paths.ProgramFilesX86, @"NVIDIA Corporation\PhysX"));
        files.Add(Path.Combine(paths.ProgramData, @"NVIDIA Corporation\Drs"));
        files.Keys.Add(@"HKLM\SOFTWARE\NVIDIA Corporation\Global");
        DriverPackage display = InfReader.Read("oem40.inf", @"C:\Windows\INF\oem40.inf", new StringReader(NvidiaDisplayInf));
        InstalledApp physx = App("reg:physx", "NVIDIA PhysX System Software") with { MsiProductCode = Guid.NewGuid() };
        InstalledApp panel = App("appx:panel", "NVIDIA Control Panel") with { Package = Package("NVIDIACorp.NVIDIAControlPanel_56jybvy8sckqj") };
        DriverCleanOptions options = DriverCleanOptions.Recommended with { NvidiaPhysX = false, KeepNvidiaProfiles = true };

        DriverCleanPlan plan = DriverCleanPlanner.Plan(Input(CleanMode.CleanAndRestart, VendorChoice.Nvidia, options, [display], [physx, panel]), paths, files);

        Assert.Equal([GpuVendor.Nvidia], plan.Vendors);
        Assert.Equal(["oem40.inf"], plan.Packages.Select(p => p.Package.PublishedName));
        Assert.Contains(plan.Leftovers, l => l.Path.EndsWith(@"\NVIDIA", StringComparison.OrdinalIgnoreCase) && l.Kind == LeftoverKind.Folder);
        Assert.DoesNotContain(plan.Leftovers, l => l.Path.Contains("PhysX", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(plan.Leftovers, l => l.Path.Contains("Drs", StringComparison.OrdinalIgnoreCase) || l.Path.EndsWith(@"\Global", StringComparison.OrdinalIgnoreCase));
        Assert.Empty(plan.Programs);
        Assert.Equal(["appx:panel"], plan.StorePackages.Select(p => p.Id));
        Assert.Contains(PlanNote.SafeModeAdvised, plan.Notes);
        Assert.All(plan.Leftovers, l => Assert.Equal(LeftoverSignal.DriverComponent, Assert.Single(l.Reasons).Signal));
        Assert.True(plan.EndsWithPowerAction);
    }

    [Fact]
    public void Oem_extensions_stay_unless_the_expert_option_is_on()
    {
        DriverPackage oem = Package("oem5.inf", DriverClasses.Extension, "Contoso Laptops", @"PCI\VEN_8086&DEV_A780");
        DriverCleanInput input = Input(CleanMode.CleanWithoutRestart, VendorChoice.Intel, DriverCleanOptions.Recommended, [oem], []) with { IsSafeMode = true };

        DriverCleanPlan kept = DriverCleanPlanner.Plan(input, Paths(), new FakeFiles());
        DriverCleanPlan removed = DriverCleanPlanner.Plan(input with { Options = DriverCleanOptions.Recommended with { IntelOemExtensions = true } }, Paths(), new FakeFiles());

        Assert.Empty(kept.Packages);
        Assert.Contains(PlanNote.OemExtensionsKept, kept.Notes);
        Assert.DoesNotContain(PlanNote.SafeModeAdvised, kept.Notes);
        Assert.Equal(PackageRole.OemExtension, Assert.Single(removed.Packages).Role);
    }

    [Fact]
    public void The_amd_pci_filter_needs_a_restart_or_shutdown()
    {
        DriverPackage filter = Package("oem9.inf", Guid.NewGuid(), "Advanced Micro Devices, Inc.", @"ACPI\PNP0A08") with { Services = ["amdkmpfd"] };

        DriverCleanPlan noRestart = DriverCleanPlanner.Plan(Input(CleanMode.CleanWithoutRestart, VendorChoice.Amd, DriverCleanOptions.Recommended, [filter], []), Paths(), new FakeFiles());
        DriverCleanPlan restart = DriverCleanPlanner.Plan(Input(CleanMode.CleanAndRestart, VendorChoice.Amd, DriverCleanOptions.Recommended, [filter], []), Paths(), new FakeFiles());
        DriverCleanPlan off = DriverCleanPlanner.Plan(Input(CleanMode.CleanAndShutdown, VendorChoice.Amd, DriverCleanOptions.Recommended with { AmdPciFilter = false }, [filter], []), Paths(), new FakeFiles());

        Assert.Empty(noRestart.Packages);
        Assert.Contains(PlanNote.PciFilterNeedsRestart, noRestart.Notes);
        Assert.Equal(PackageRole.PciFilter, Assert.Single(restart.Packages).Role);
        Assert.Empty(off.Packages);
    }

    [Fact]
    public void Shader_cache_only_touches_caches_in_every_profile_and_the_system_profile()
    {
        var files = new FakeFiles();
        DriverPaths paths = Paths();
        string alice = Path.Combine(paths.UsersRoot, "alice");
        files.Add(alice);
        files.Add(Path.Combine(paths.UsersRoot, "Public"));
        files.Add(Path.Combine(alice, @"AppData\Local\D3DSCache"));
        files.Add(Path.Combine(alice, @"AppData\Local\NVIDIA\DXCache"));
        files.Add(Path.Combine(alice, @"AppData\LocalLow\NVIDIA\PerDriverVersion"));
        files.Add(Path.Combine(paths.SystemProfile, @"AppData\Local\NVIDIA\GLCache"));
        files.Add(Path.Combine(paths.UsersRoot, @"Public\AppData\Local\D3DSCache"));
        files.Add(Path.Combine(paths.SystemDrive, "NVIDIA"));

        DriverCleanPlan plan = DriverCleanPlanner.Plan(Input(CleanMode.ShaderCacheOnly, VendorChoice.Nvidia, DriverCleanOptions.Recommended, [], []), paths, files);

        Assert.False(plan.RemovesDrivers);
        Assert.False(plan.EndsWithPowerAction);
        Assert.Empty(plan.Leftovers);
        Assert.Empty(plan.Packages);
        Assert.Equal(4, plan.Caches.Count);
        Assert.DoesNotContain(plan.Caches, c => c.Path.Contains(@"\Public\", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(plan.Caches, c => c.Path.StartsWith(paths.SystemProfile, StringComparison.OrdinalIgnoreCase));
        Assert.All(plan.Caches, c => Assert.Equal(LeftoverKind.Folder, c.Kind));
    }

    [Fact]
    public void Caches_of_a_vendor_are_skipped_when_its_shader_option_is_off_but_directx_stays()
    {
        var files = new FakeFiles();
        DriverPaths paths = Paths();
        string bob = Path.Combine(paths.UsersRoot, "bob");
        files.Add(bob);
        files.Add(Path.Combine(bob, @"AppData\Local\D3DSCache"));
        files.Add(Path.Combine(bob, @"AppData\Local\NVIDIA\DXCache"));

        IReadOnlyList<LeftoverItem> caches = DriverCleanPlanner.Caches([GpuVendor.Nvidia], CleanMode.CleanAndRestart, DriverCleanOptions.Recommended with { NvidiaShaderCache = false }, paths, files);

        Assert.Equal([Path.Combine(bob, @"AppData\Local\D3DSCache")], caches.Select(c => c.Path));
    }

    [Fact]
    public void Scaling_reset_lists_every_per_monitor_key()
    {
        var files = new FakeFiles();
        files.SubKeyMap[DriverPaths.PerMonitorScalingKey] = ["MON1_0", "MON2_1"];
        DriverCleanOptions options = DriverCleanOptions.Recommended with { ResetDisplayScaling = true };

        DriverCleanPlan plan = DriverCleanPlanner.Plan(Input(CleanMode.CleanAndRestart, VendorChoice.Intel, options, [], []), Paths(), files);

        Assert.Equal(2, plan.Leftovers.Count(l => l.Path.StartsWith(DriverPaths.PerMonitorScalingKey + @"\", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task The_runner_works_in_order_and_ends_with_the_power_action()
    {
        DriverPackage display = Package("oem40.inf", DriverClasses.Display, "NVIDIA", @"PCI\VEN_10DE&DEV_2484");
        DriverPackage component = Package("oem41.inf", DriverClasses.SoftwareComponent, "NVIDIA", @"SWC\VEN_10DE&AID_0001");
        InstalledApp program = App("reg:nv", "NVIDIA FrameView SDK") with { MsiProductCode = Guid.Parse("11111111-2222-3333-4444-555555555555") };
        var plan = new DriverCleanPlan(CleanMode.CleanAndRestart, [GpuVendor.Nvidia])
        {
            Adapters = [Adapter(1, GpuVendor.Nvidia)],
            Packages = [new PlannedPackage(display, PackageRole.Display, GpuVendor.Nvidia), new PlannedPackage(component, PackageRole.VendorComponent, GpuVendor.Nvidia)],
            Programs = [program],
            Processes = ["nvcontainer"],
            Leftovers = [Leftover(@"C:\NVIDIA")],
            Caches = [Leftover(@"C:\Users\a\AppData\Local\D3DSCache")],
        };
        var system = new FakeDisplay();
        var actions = new FakeActions(system.Calls);
        var runner = new DriverCleanRunner(system, actions, @"C:\Windows\System32", NullLogger.Instance);

        DriverCleanResult result = await runner.RunAsync(plan, DriverCleanOptions.Recommended, null, TestContext.Current.CancellationToken);

        Assert.Equal(
        [
            "restore", "stop nvcontainer", @"run C:\Windows\System32\msiexec.exe /x {11111111-2222-3333-4444-555555555555} /qn /norestart",
            @"device PCI\VEN_10DE&DEV_2484\1", @"package C:\Windows\INF\oem41.inf", @"package C:\Windows\INF\oem40.inf",
            "clean display-driver.nvidia recycle 1", "clean display-driver.nvidia.cache permanent 1", @"run C:\Windows\System32\shutdown.exe /r /t 15",
        ], system.Calls);
        Assert.Equal(0, result.Failures);
        Assert.Equal(2, result.Transactions.Count);
    }

    [Fact]
    public async Task Shader_cache_only_runs_no_restore_point_no_removal_and_no_power_action()
    {
        var plan = new DriverCleanPlan(CleanMode.ShaderCacheOnly, [GpuVendor.Amd]) { Caches = [Leftover(@"C:\Users\a\AppData\Local\AMD\DxCache")] };
        var system = new FakeDisplay();
        var runner = new DriverCleanRunner(system, new FakeActions(system.Calls), @"C:\Windows\System32", NullLogger.Instance);

        await runner.RunAsync(plan, DriverCleanOptions.Recommended, null, TestContext.Current.CancellationToken);

        Assert.Equal(["clean display-driver.amd.cache permanent 1"], system.Calls);
    }

    [Fact]
    public void Power_and_msi_arguments_are_fixed()
    {
        Assert.Equal(["/s", "/t", "15"], DriverCleanRunner.PowerArguments(CleanMode.CleanAndShutdown));
        Assert.Equal(["/r", "/t", "15"], DriverCleanRunner.PowerArguments(CleanMode.CleanAndRestart));
        Assert.Equal("/x", DriverCleanRunner.MsiArguments(Guid.Empty)[0]);
    }

    [Fact]
    public void Preventing_driver_updates_writes_both_values_and_defaults_undo_them()
    {
        IReadOnlyList<SettingChange> prevent = WindowsUpdateDrivers.Prevent();
        IReadOnlyList<SettingChange> defaults = WindowsUpdateDrivers.Defaults();

        SettingChange exclude = Assert.Single(prevent, c => c.Name == WindowsUpdateDrivers.ExcludeValue);
        SettingChange search = Assert.Single(prevent, c => c.Name == WindowsUpdateDrivers.SearchOrderValue);
        Assert.Equal(WindowsUpdateDrivers.PolicyKey, exclude.Target);
        Assert.Equal(1, BinaryPrimitives.ReadInt32LittleEndian(exclude.ValueAfter!.Data));
        Assert.Equal(WindowsUpdateDrivers.SearchKey, search.Target);
        Assert.Equal(0, BinaryPrimitives.ReadInt32LittleEndian(search.ValueAfter!.Data));
        Assert.Null(Assert.Single(defaults, c => c.Name == WindowsUpdateDrivers.ExcludeValue).ValueAfter);
        Assert.Equal(1, BinaryPrimitives.ReadInt32LittleEndian(Assert.Single(defaults, c => c.Name == WindowsUpdateDrivers.SearchOrderValue).ValueAfter!.Data));
        Assert.True(new DriverUpdatePolicy(1, null).IsPrevented);
        Assert.True(new DriverUpdatePolicy(null, 0).IsPrevented);
        Assert.False(new DriverUpdatePolicy(null, 1).IsPrevented);
    }

    [Fact]
    public async Task Safe_mode_is_armed_once_with_a_return_entry_and_rolls_back_on_failure()
    {
        var platform = new FakeSafeBoot();
        var boot = new SafeModeBoot(platform, @"C:\Windows\System32", NullLogger.Instance);

        Assert.Equal(SafeBootResult.Armed, await boot.ArmAsync(network: false, TestContext.Current.CancellationToken));
        Assert.Equal(["/set", "{current}", "safeboot", "minimal"], platform.Calls[0]);
        Assert.True(platform.MarkerExists);
        Assert.Equal(boot.ReturnCommand, platform.RunOnce[SafeModeBoot.RunOnceName]);


        var failing = new FakeSafeBoot { NextCode = 1 };
        Assert.Equal(SafeBootResult.Failed, await new SafeModeBoot(failing, @"C:\Windows\System32", NullLogger.Instance).ArmAsync(network: true, TestContext.Current.CancellationToken));
        Assert.False(failing.MarkerExists);
        Assert.Empty(failing.RunOnce);
    }

    [Fact]
    public async Task Safe_mode_restore_runs_only_after_niskala_armed_it()
    {
        var idle = new FakeSafeBoot();
        Assert.Equal(SafeBootResult.NothingToDo, await new SafeModeBoot(idle, @"C:\Windows\System32", NullLogger.Instance).RestoreAsync(TestContext.Current.CancellationToken));
        Assert.Empty(idle.Calls);

        var armed = new FakeSafeBoot();
        armed.WriteMarker();
        armed.SetRunOnce(SafeModeBoot.RunOnceName, "x");
        Assert.Equal(SafeBootResult.Restored, await new SafeModeBoot(armed, @"C:\Windows\System32", NullLogger.Instance).RestoreAsync(TestContext.Current.CancellationToken));
        Assert.Equal(SafeModeBoot.LeaveArguments, armed.Calls.Single());
        Assert.False(armed.MarkerExists);
        Assert.Empty(armed.RunOnce);

        var stuck = new FakeSafeBoot { NextCode = 1 };
        stuck.WriteMarker();
        stuck.SetRunOnce(SafeModeBoot.RunOnceName, "x");
        Assert.Equal(SafeBootResult.Failed, await new SafeModeBoot(stuck, @"C:\Windows\System32", NullLogger.Instance).RestoreAsync(TestContext.Current.CancellationToken));
        Assert.True(stuck.RunOnce.ContainsKey(SafeModeBoot.RunOnceName));
    }

    [Fact]
    public async Task Safe_mode_reopens_niskala_on_the_display_driver_page_once()
    {
        const string Launcher = @"D:\Tools\Niskala Utilities\Niskala.exe";
        var platform = new FakeSafeBoot();
        var boot = new SafeModeBoot(platform, @"C:\Windows\System32", NullLogger.Instance, Launcher);

        Assert.Equal(SafeBootResult.Armed, await boot.ArmAsync(network: false, TestContext.Current.CancellationToken));
        Assert.Equal("*NiskalaSafeMode", SafeModeBoot.LaunchName);
        Assert.Equal("\"D:\\Tools\\Niskala Utilities\\Niskala.exe\" --display-driver-cleaner", platform.RunOnce[SafeModeBoot.LaunchName]);
        Assert.Equal(boot.ReturnCommand, platform.RunOnce[SafeModeBoot.RunOnceName]);

        Assert.False(boot.ForgetLaunch(safeMode: true));
        Assert.True(platform.RunOnce.ContainsKey(SafeModeBoot.LaunchName));
        Assert.True(boot.ForgetLaunch(safeMode: false));
        Assert.False(platform.RunOnce.ContainsKey(SafeModeBoot.LaunchName));
        Assert.False(boot.ForgetLaunch(safeMode: false));

        var failing = new FakeSafeBoot { NextCode = 1 };
        Assert.Equal(SafeBootResult.Failed, await new SafeModeBoot(failing, @"C:\Windows\System32", NullLogger.Instance, Launcher).ArmAsync(network: false, TestContext.Current.CancellationToken));
        Assert.Empty(failing.RunOnce);

        var plain = new FakeSafeBoot();
        await new SafeModeBoot(plain, @"C:\Windows\System32", NullLogger.Instance).ArmAsync(network: false, TestContext.Current.CancellationToken);
        Assert.False(plain.RunOnce.ContainsKey(SafeModeBoot.LaunchName));
    }

    [Theory]
    [InlineData(new[] { "--display-driver-cleaner" }, true)]
    [InlineData(new[] { @"C:\Niskala\lib\Niskala.exe", "--DISPLAY-DRIVER-CLEANER" }, true)]
    [InlineData(new[] { "--track", @"C:\setup.exe" }, false)]
    [InlineData(new string[0], false)]
    public void The_display_driver_switch_is_found_in_any_position(string[] args, bool expected) =>
        Assert.Equal(expected, SafeModeBoot.WantsDisplayDrivers(args));

    private static DriverPaths Paths() => new(
        @"C:\", @"C:\Program Files", @"C:\Program Files (x86)", @"C:\ProgramData", @"C:\Users\me\AppData\Local", @"C:\Users",
        @"C:\Windows\System32\config\systemprofile", @"C:\Windows\INF");

    private static DriverCleanInput Input(CleanMode mode, VendorChoice choice, DriverCleanOptions options, IReadOnlyList<DriverPackage> packages, IReadOnlyList<InstalledApp> apps) =>
        new(mode, choice, options, [], [], packages, apps, IsSafeMode: false);

    private static DisplayAdapter Adapter(int number, GpuVendor vendor) =>
        new(number, $"Adapter {number}", vendor, $"dev{number}", vendor == GpuVendor.Nvidia ? $@"PCI\VEN_10DE&DEV_2484\{number}" : $"dev{number}");

    private static DriverPackage Package(string name, Guid classGuid, string provider, string hardwareId) =>
        new(name, $@"C:\Windows\INF\{name}") { ClassGuid = classGuid, Provider = provider, HardwareIds = [hardwareId] };

    private static PackageDetails Package(string familyName) =>
        new(familyName.Replace("_", "_1.0.0.0_x64__", StringComparison.Ordinal), familyName, PackageSignatureKind.Store, null, null, false);

    private static InstalledApp App(string id, string name) => new() { Id = id, Sources = AppSources.Registry, Scope = InstallScope.Machine, DisplayName = name };

    private static LeftoverItem Leftover(string path) => new(LeftoverKind.Folder, path, null, 100, ConfidenceTier.Safe, []);

    private sealed class FakeFiles : IDriverFileSystem
    {
        private readonly HashSet<string> _folders = new(StringComparer.OrdinalIgnoreCase);

        public HashSet<string> Keys { get; } = new(StringComparer.OrdinalIgnoreCase);

        public Dictionary<string, IReadOnlyList<string>> SubKeyMap { get; } = new(StringComparer.OrdinalIgnoreCase);

        public void Add(string folder) => _folders.Add(folder.TrimEnd('\\'));

        public bool DirectoryExists(string path) => _folders.Contains(path.TrimEnd('\\'));

        public IReadOnlyList<string> Directories(string path) =>
            [.. _folders.Where(f => string.Equals(Path.GetDirectoryName(f), path.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))];

        public bool KeyExists(string path) => Keys.Contains(path);

        public IReadOnlyList<string> SubKeys(string path) => SubKeyMap.GetValueOrDefault(path) ?? [];
    }

    private sealed class FakeDisplay : IDisplaySystem
    {
        public List<string> Calls { get; } = [];

        public IReadOnlyList<DeviceRecord> Adapters { get; init; } = [];

        public Dictionary<string, DriverKeyValues> Values { get; } = new(StringComparer.OrdinalIgnoreCase);

        public BootMode BootMode => BootMode.Normal;

        public IReadOnlyList<DeviceRecord> Devices(Guid classGuid, bool presentOnly) => classGuid == DeviceSetupNative.DisplayClass ? Adapters : [];

        public DriverKeyValues? DriverValues(string driverKey) => Values.GetValueOrDefault(driverKey);

        public int RemoveDevice(Guid classGuid, string instanceId, out bool needsReboot)
        {
            Calls.Add("device " + instanceId);
            needsReboot = false;
            return 0;
        }

        public int UninstallDriverPackage(string infPath, out bool needsReboot)
        {
            Calls.Add("package " + infPath);
            needsReboot = true;
            return 0;
        }
    }

    private sealed class FakeActions(List<string> calls) : IDriverCleanActions
    {
        public Task<RestorePointRecord> CreateRestorePointAsync(string description, CancellationToken cancellationToken)
        {
            calls.Add("restore");
            return Task.FromResult(new RestorePointRecord(true, 1, description, null));
        }

        public int StopProcesses(IReadOnlyList<string> names)
        {
            calls.Add("stop " + string.Join(',', names));
            return names.Count;
        }

        public Task<int> RunAsync(string program, IReadOnlyList<string> arguments, TimeSpan timeout, CancellationToken cancellationToken)
        {
            calls.Add($"run {program} {string.Join(' ', arguments)}");
            return Task.FromResult(0);
        }

        public Task<bool> RemoveStorePackageAsync(string packageFullName, CancellationToken cancellationToken)
        {
            calls.Add("store " + packageFullName);
            return Task.FromResult(true);
        }

        public Task<TransactionRecord> CleanAsync(string subjectId, string subjectName, IReadOnlyList<LeftoverItem> items, bool permanent, CancellationToken cancellationToken)
        {
            calls.Add($"clean {subjectId} {(permanent ? "permanent" : "recycle")} {items.Count}");
            return Task.FromResult(new TransactionRecord
            {
                SchemaVersion = 1,
                Id = Guid.NewGuid().ToString("N"),
                Kind = TransactionKind.DriverClean,
                AppId = subjectId,
                StartedAt = DateTimeOffset.UnixEpoch,
                Items = [.. items.Select(i => new RemovalRecord(i.Kind, i.Path, i.ValueName, RemovalStatus.Removed))],
            });
        }
    }

    private sealed class FakeSafeBoot : ISafeBootPlatform
    {
        public List<IReadOnlyList<string>> Calls { get; } = [];

        public Dictionary<string, string> RunOnce { get; } = [];

        public int NextCode { get; set; }

        public bool MarkerExists { get; private set; }

        public Task<int> RunBcdEditAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
        {
            Calls.Add(arguments);
            return Task.FromResult(NextCode);
        }

        public void SetRunOnce(string name, string? command)
        {
            if (command is null)
            {
                RunOnce.Remove(name);
            }
            else
            {
                RunOnce[name] = command;
            }
        }

        public bool RunOnceExists(string name) => RunOnce.ContainsKey(name);

        public void WriteMarker() => MarkerExists = true;

        public void DeleteMarker() => MarkerExists = false;
    }
}
