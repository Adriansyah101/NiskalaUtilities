using System.Text.RegularExpressions;
using Niskala.UI.Services;
using Niskala.UI.ViewModels;
using Niskala.UI.Views;

namespace Niskala.UI.Tests;

public sealed class LayoutContractTests
{
    private static string View(string name) => Repo.Read("src", "Niskala.UI", "Views", name);

    private static string Element(string xaml, string marker, string end)
    {
        int at = xaml.IndexOf(marker, StringComparison.Ordinal);
        Assert.True(at > 0, marker);
        int start = xaml.LastIndexOf('<', at);
        return xaml[start..(xaml.IndexOf(end, at, StringComparison.Ordinal) + end.Length)];
    }

    private static string RootElement(string xaml)
    {
        string body = Regex.Replace(xaml, "<UserControl\\.Resources>.*?</UserControl\\.Resources>", string.Empty, RegexOptions.Singleline);
        Match root = Regex.Match(body, "<UserControl[^>]*>\\s*<(?<tag>[A-Za-z:]+)", RegexOptions.Singleline);
        Assert.True(root.Success);
        return root.Groups["tag"].Value;
    }

    [Fact]
    public void Folds_take_two_hundred_milliseconds_and_ease_out()
    {
        Assert.InRange(NavMotion.Accordion.TotalMilliseconds, 180, 220);
        Assert.Equal(TimeSpan.FromMilliseconds(200), NavMotion.Accordion);
        Assert.Contains("new CubicEase { EasingMode = EasingMode.EaseOut }", View("Motion.cs"), StringComparison.Ordinal);
        Assert.Contains("EnableDependentAnimation = true", View("Motion.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void The_chevron_turns_half_a_circle_over_the_fold_duration()
    {
        Assert.Equal(0d, NavMotion.ChevronAngle(false));
        Assert.Equal(180d, NavMotion.ChevronAngle(true));
        Assert.Equal(NavMotion.Accordion, NavMotion.Turn(0, expanded: true, inFlight: false, enabled: true));
        Assert.Equal(NavMotion.Accordion, NavMotion.Turn(180, expanded: false, inFlight: false, enabled: true));
        Assert.Equal(TimeSpan.Zero, NavMotion.Turn(180, expanded: true, inFlight: false, enabled: true));
        Assert.Equal(TimeSpan.Zero, NavMotion.Turn(0, expanded: true, inFlight: false, enabled: false));
        Assert.Equal(0xE70D, FoldChevron.GlyphCode);
    }

    [Fact]
    public void A_click_during_a_fold_jumps_straight_to_the_final_state()
    {
        Assert.Equal(TimeSpan.Zero, NavMotion.Interrupt(inFlight: true, NavMotion.Accordion));
        Assert.Equal(NavMotion.Accordion, NavMotion.Interrupt(inFlight: false, NavMotion.Accordion));
        Assert.Equal(TimeSpan.Zero, NavMotion.Turn(90, expanded: false, inFlight: true, enabled: true));

        string accordion = View("Accordion.cs");
        Assert.Contains("NavMotion.Interrupt(inFlight,", accordion, StringComparison.Ordinal);
        Assert.Contains(".Tween(this, nameof(Height), from, to, duration)", accordion, StringComparison.Ordinal);
        Assert.Contains(".Tween(this, nameof(Opacity), fade, expanded ? 1 : 0, duration)", accordion, StringComparison.Ordinal);
        Assert.Contains("Clip = new RectangleGeometry", accordion, StringComparison.Ordinal);
        string chevron = View("FoldChevron.cs");
        Assert.Contains("NavMotion.Turn(from, expanded, inFlight,", chevron, StringComparison.Ordinal);
        Assert.Contains("nameof(RotateTransform.Angle)", chevron, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("SelectiveCleanPage.xaml", 2)]
    [InlineData("QuickScanPage.xaml", 2)]
    [InlineData("RegistryIntegrityPage.xaml", 1)]
    [InlineData("DriveOptimizerPage.xaml", 1)]
    public void Listed_pages_fold_with_the_animated_container_instead_of_expanders_or_instant_visibility(string page, int folds)
    {
        string xaml = View(page);

        Assert.DoesNotContain("<Expander", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("ExpandGlyph", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("Format.Visible(IsExpanded)", xaml, StringComparison.Ordinal);
        Assert.Equal(folds, Regex.Count(xaml, "<views:Accordion "));
        Assert.Equal(folds, Regex.Count(xaml, "<views:FoldChevron "));
    }

    [Fact]
    public void Rail_categories_turn_one_chevron_through_a_two_hundred_millisecond_state()
    {
        string shell = View("ShellView.xaml");
        string fold = Element(shell, "x:Name=\"FoldStates\"", "</VisualStateGroup>");

        Assert.Contains("GeneratedDuration=\"0:0:0.2\"", fold, StringComparison.Ordinal);
        Assert.Contains("<CubicEase EasingMode=\"EaseOut\" />", fold, StringComparison.Ordinal);
        Assert.Contains("Storyboard.TargetName=\"TrailingTurn\" Storyboard.TargetProperty=\"Angle\" To=\"180\"", fold, StringComparison.Ordinal);
        Assert.Contains("<RotateTransform x:Name=\"TrailingTurn\" Angle=\"0\" />", shell, StringComparison.Ordinal);
        Assert.Contains("TrailingGlyph=\"&#xE70D;\" IsExpanded=\"{x:Bind IsExpanded, Mode=OneWay}\"", shell, StringComparison.Ordinal);
        Assert.Contains("<views:Accordion IsExpanded=\"{x:Bind ShowPages, Mode=OneWay}\">", shell, StringComparison.Ordinal);
        Assert.Contains("NavMotion.FoldState(IsExpanded)", View("NavButton.cs"), StringComparison.Ordinal);
        Assert.Equal(("Unfolded", "Folded"), (NavMotion.FoldState(true), NavMotion.FoldState(false)));
    }

    [Fact]
    public void No_page_wraps_its_whole_content_in_an_outer_scroll_viewer()
    {
        string folder = Path.Combine(Repo.Root, "src", "Niskala.UI", "Views");
        string[] pages = [.. Directory.EnumerateFiles(folder, "*Page.xaml").Select(Path.GetFileName).OfType<string>()];

        Assert.Contains("SettingsPage.xaml", pages);
        Assert.Contains("DisplayDriverPage.xaml", pages);
        Assert.All(pages, page => Assert.NotEqual("ScrollViewer", RootElement(View(page))));
        Assert.DoesNotContain("PageScroller", View("SettingsPage.xaml"), StringComparison.Ordinal);
    }

    [Fact]
    public void Display_driver_cleaner_keeps_the_log_left_and_only_vendor_safety_and_actions_right()
    {
        string page = View("DisplayDriverPage.xaml");
        string columns = Element(page, "x:Name=\"DriverColumns\"", "</Grid.ColumnDefinitions>");
        Assert.Contains("<ColumnDefinition Width=\"1.15*\"", columns, StringComparison.Ordinal);
        Assert.Contains("<ColumnDefinition Width=\"1*\"", columns, StringComparison.Ordinal);
        Assert.DoesNotContain("<ScrollViewer", page, StringComparison.Ordinal);
        Assert.DoesNotContain("x:Name=\"SafeModeBar\"", page, StringComparison.Ordinal);

        int hardware = page.IndexOf("<Border x:Name=\"HardwareCard\"", StringComparison.Ordinal);
        int log = page.IndexOf("x:Name=\"DriverLog\"", StringComparison.Ordinal);
        int right = page.IndexOf("x:Name=\"RightColumn\" Grid.Column=\"1\"", StringComparison.Ordinal);
        Assert.True(hardware > 0 && hardware < log && log < right);

        string rightRows = Element(page, "x:Name=\"RightColumn\"", "</Grid.RowDefinitions>");
        Assert.Matches("<RowDefinition Height=\"Auto\" />\\s*<RowDefinition Height=\"Auto\" />\\s*<RowDefinition Height=\"\\*\" />", rightRows);
        int vendor = page.IndexOf("x:Name=\"VendorCard\"", StringComparison.Ordinal);
        int safety = page.IndexOf("x:Name=\"SafetyCard\" Grid.Row=\"1\"", StringComparison.Ordinal);
        int cleaning = page.IndexOf("x:Name=\"CleaningCard\" Grid.Row=\"2\"", StringComparison.Ordinal);
        Assert.True(right < vendor && vendor < safety && safety < cleaning);

        string summary = page[safety..cleaning];
        foreach (string status in (string[])["ViewModel.SafeModeStatus", "ViewModel.RestorePointStatus", "ViewModel.UpdateBlockStatus", "x:Name=\"SafeModeButton\""])
        {
            Assert.Contains(status, summary, StringComparison.Ordinal);
        }

        string actions = page[cleaning..];
        string[] buttons = [.. Regex.Matches(actions, "<Button x:Name=\"(\\w+)\" Grid.Row=\"(\\d)\"").Select(m => m.Groups[1].Value)];
        Assert.Equal(["CleanRestartButton", "CleanNoRestartButton", "CleanShutdownButton", "ShaderOnlyButton"], buttons);
        Assert.DoesNotContain("OptionTabs", page[right..], StringComparison.Ordinal);
    }

    [Fact]
    public void Driver_options_open_from_their_own_button_with_vendor_tabs_update_block_and_reset()
    {
        string page = View("DisplayDriverPage.xaml");
        string flyout = Element(page, "x:Name=\"DriverOptionsButton\"", "</Button.Flyout>");

        int columns = page.IndexOf("x:Name=\"DriverColumns\"", StringComparison.Ordinal);
        Assert.True(page.IndexOf("x:Name=\"DriverOptionsButton\"", StringComparison.Ordinal) < columns);
        Assert.Equal(["GeneralTab", "NvidiaTab", "AmdTab", "IntelTab", "QualcommTab"], Regex.Matches(flyout, "<SelectorBarItem x:Name=\"(\\w+)\"").Select(m => m.Groups[1].Value));
        foreach (string part in (string[])["x:Name=\"ResetOptionsButton\"", "x:Name=\"PreventUpdatesSwitch\"", "x:Name=\"RestoreUpdatesButton\"", "x:Name=\"OptionList\"", "x:Name=\"ExpertList\""])
        {
            Assert.Contains(part, flyout, StringComparison.Ordinal);
        }

        Assert.Equal(2, Regex.Count(flyout, "<views:ColumnsPanel Columns=\"2\""));
        Assert.Contains("Motion.Enter(OptionBody);", View("DisplayDriverPage.xaml.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void Settings_split_into_four_tab_panels_with_updates_pinned_beside_a_full_height_notes_scroller()
    {
        string page = View("SettingsPage.xaml");
        string host = Element(page, "x:Name=\"TabHost\"", ">");
        Assert.Contains("Grid.Row=\"2\"", host, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"SettingsTabBar\" Grid.Row=\"1\" SelectionChanged=\"OnTabChanged\"", page, StringComparison.Ordinal);

        foreach ((string panel, string flag) in (ValueTuple<string, string>[])[("GeneralPanel", "IsGeneralTab"), ("BatteryCard", "IsPowerTab"), ("IntegrationsPanel", "IsIntegrationsTab"), ("UpdatesPanel", "IsUpdatesTab")])
        {
            Assert.Contains($"Visibility=\"{{x:Bind services:Format.Visible(ViewModel.{flag}), Mode=OneWay}}\"", Element(page, $"x:Name=\"{panel}\"", ">"), StringComparison.Ordinal);
        }

        string general = page[page.IndexOf("x:Name=\"GeneralPanel\"", StringComparison.Ordinal)..page.IndexOf("x:Name=\"BatteryCard\"", StringComparison.Ordinal)];
        foreach (string part in (string[])["x:Name=\"ThemeChoice\"", "x:Name=\"LanguageChoice\"", "ViewModel.OpenDriversInSafeMode", "ViewModel.OpenLogsCommand", "ViewModel.OpenBackupsCommand"])
        {
            Assert.Contains(part, general, StringComparison.Ordinal);
        }

        string integrations = page[page.IndexOf("x:Name=\"IntegrationsPanel\"", StringComparison.Ordinal)..page.IndexOf("x:Name=\"UpdatesPanel\"", StringComparison.Ordinal)];
        foreach (string part in (string[])["ViewModel.Tracker.ExplorerMenu", "ViewModel.Tracker.WatchInstallers", "ViewModel.RestorePointsByDefault", "ViewModel.ExclusionsText", "ViewModel.ManageExclusionsCommand"])
        {
            Assert.Contains(part, integrations, StringComparison.Ordinal);
        }

        int check = page.IndexOf("x:Name=\"CheckButton\"", StringComparison.Ordinal);
        int apply = page.IndexOf("x:Name=\"ApplyButton\"", StringComparison.Ordinal);
        int cancel = page.IndexOf("x:Name=\"CancelUpdateButton\"", StringComparison.Ordinal);
        int notes = page.IndexOf("x:Name=\"NotesCard\" Grid.Column=\"1\"", StringComparison.Ordinal);
        int scroller = page.IndexOf("x:Name=\"NotesScroller\"", StringComparison.Ordinal);
        int history = page.IndexOf("x:Name=\"HistoryList\"", StringComparison.Ordinal);
        Assert.True(check > 0 && check < apply && apply < cancel && cancel < notes && notes < scroller && scroller < history);
        Assert.Matches("<RowDefinition Height=\"Auto\" />\\s*<RowDefinition Height=\"\\*\" />", Element(page, "x:Name=\"NotesCard\"", "</Grid.RowDefinitions>"));
        Assert.DoesNotContain("MaxHeight", page, StringComparison.Ordinal);
        Assert.Equal(["NotesScroller"], Regex.Matches(page, "<ScrollViewer x:Name=\"(\\w+)\"").Select(m => m.Groups[1].Value));
    }

    [Fact]
    public void The_settings_tab_is_remembered_and_the_update_badge_opens_updates()
    {
        Assert.Equal(["General", "Power", "Integrations", "Updates"], SettingsTabs.All.Select(SettingsTabs.Id));
        Assert.Equal(SettingsTab.Updates, SettingsTabs.Parse("Updates"));
        Assert.Equal(SettingsTab.General, SettingsTabs.Parse(null));
        Assert.Equal(SettingsTab.General, SettingsTabs.Parse("7"));
        Assert.Equal(SettingsTab.General, SettingsTabs.Parse("updates"));
        Assert.Equal(SettingsTab.Power, SettingsTabs.At(1));
        Assert.Equal(SettingsTab.General, SettingsTabs.At(9));
        Assert.Equal("Integrations", new UiSettings { SettingsTab = "Integrations" }.Sanitized().SettingsTab);
        Assert.Equal("General", new UiSettings { SettingsTab = "Bogus" }.Sanitized().SettingsTab);
        Assert.Equal(SettingsTab.Power, SettingsViewModel.TabOf(SettingsCard.Battery));
        Assert.Equal(SettingsTab.Updates, SettingsViewModel.TabOf(SettingsCard.Updates));
        Assert.Equal(SettingsTab.General, SettingsViewModel.TabOf(SettingsCard.Appearance));

        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("{\"settingsTab\":\"Power\",\"resumeOnExit\":true}"));
        UiSettings read = UiSettings.Read(stream);
        Assert.Equal(("Power", true, false), (read.SettingsTab, read.ResumeOnExit, read.SkipRestorePoints));

        string model = Repo.Read("src", "Niskala.UI", "ViewModels", "SettingsViewModel.cs");
        Assert.Contains("AppPrefs.Change(s => s with { SettingsTab = SettingsTabs.Id(value) });", model, StringComparison.Ordinal);
        Assert.Contains("if (_services.Updates.IsAvailable)", Repo.Read("src", "Niskala.UI", "Views", "ShellView.xaml.cs"), StringComparison.Ordinal);
        Assert.Contains("Motion.Enter(ViewModel.Tab switch", View("SettingsPage.xaml.cs"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("SelectiveCleanPage.xaml", "CleanOptionsButton", "ViewModel.S.CleanOptions", "x:Name=\"ShowUninstalled\"|x:Name=\"PermanentOption\"|x:Name=\"RestorePointOption\"")]
    [InlineData("QuickScanPage.xaml", "ScanOptionsButton", "ViewModel.S.ScanOptions", "x:Name=\"RestorePointOption\"")]
    [InlineData("RegistryIntegrityPage.xaml", "OptionsExclusionsButton", "ViewModel.S.OptionsAndExclusions", "x:Name=\"RestorePointOption\"|ViewModel.Exclusions|RestoreCommand|ViewModel.ClearIgnoredCommand")]
    [InlineData("DriveOptimizerPage.xaml", "ScheduleButton", "ViewModel.S.ScheduleButton", "x:Name=\"ScheduleBox\"|x:Name=\"AcPowerBox\"|x:Name=\"ThresholdBox\"")]
    [InlineData("TrackerPage.xaml", "TrackerOptionsButton", "ViewModel.S.TrackerOptions", "ViewModel.ExplorerMenu|ViewModel.WatchInstallers")]
    [InlineData("AppsPage.xaml", "ViewOptionsButton", "ViewModel.S.ViewOptions", "ViewModel.ShowRegistryApps|ViewModel.ShowMsiApps|ViewModel.ShowStoreApps|ViewModel.MeasureFolders")]
    [InlineData("ResourceControlPage.xaml", "FilterOptionsButton", "ViewModel.S.FilterOptions", "ViewModel.HideMicrosoft|ViewModel.HideWindows")]
    [InlineData("ProcessSuspendPage.xaml", "SuspendOptionsButton", "ViewModel.S.SuspendOptions", "ViewModel.IdleOnly|ViewModel.HideProtected|ViewModel.ResumeOnExit")]
    [InlineData("RepairPage.xaml", "RepairSourceButton", "ViewModel.S.RepairSourceButton", "ViewModel.SourceText|OnPickSource|ViewModel.ClearSourceCommand")]
    public void Each_page_keeps_its_extra_settings_behind_one_options_button(string pageName, string button, string label, string contents)
    {
        string page = View(pageName);
        string options = Element(page, $"x:Name=\"{button}\"", "</Button.Flyout>");

        Assert.Contains($"AutomationProperties.Name=\"{{x:Bind {label}}}\"", options, StringComparison.Ordinal);
        Assert.Contains("<Flyout Placement=\"BottomEdgeAlignedRight\"", options, StringComparison.Ordinal);
        string outside = page.Replace(options, string.Empty, StringComparison.Ordinal);
        foreach (string part in contents.Split('|'))
        {
            Assert.Contains(part, options, StringComparison.Ordinal);
            if (part.StartsWith("x:Name", StringComparison.Ordinal) || part.StartsWith("ViewModel.Show", StringComparison.Ordinal) || part.StartsWith("ViewModel.Hide", StringComparison.Ordinal))
            {
                Assert.DoesNotContain(part, outside, StringComparison.Ordinal);
            }
        }
    }

    [Theory]
    [InlineData("SelectiveCleanPage.xaml", "CleanOptionsButtonBadge", "ViewModel.Permanent", "ViewModel.S.PermanentActive")]
    [InlineData("DriveOptimizerPage.xaml", "ScheduleButtonBadge", "ViewModel.IsScheduleOn", "ViewModel.S.ScheduleActive")]
    public void Options_buttons_carry_a_badge_while_a_risky_or_scheduled_choice_is_on(string pageName, string badge, string flag, string tip)
    {
        string dot = Element(View(pageName), $"x:Name=\"{badge}\"", "/>");

        Assert.Contains($"Visibility=\"{{x:Bind services:Format.Visible({flag}), Mode=OneWay}}\"", dot, StringComparison.Ordinal);
        Assert.Contains($"ToolTipService.ToolTip=\"{{x:Bind {tip}}}\"", dot, StringComparison.Ordinal);
    }

    [Fact]
    public void Tab_switches_fade_and_rise_into_place_over_one_hundred_sixty_milliseconds()
    {
        Assert.Equal(TimeSpan.FromMilliseconds(160), NavMotion.TabEnter);
        Assert.Equal(NavMotion.TabEnter, NavMotion.Enter(enabled: true));
        Assert.Equal(TimeSpan.Zero, NavMotion.Enter(enabled: false));
        Assert.InRange(NavMotion.TabRise, 4, 12);

        string motion = View("Motion.cs");
        Assert.Contains(".Tween(element, nameof(UIElement.Opacity), 0, 1, duration)", motion, StringComparison.Ordinal);
        Assert.Contains(".Tween(shift, nameof(TranslateTransform.Y), NavMotion.TabRise, 0, duration)", motion, StringComparison.Ordinal);
        Assert.Contains("Motion.Enter(", View("DriveOptimizerPage.xaml.cs"), StringComparison.Ordinal);
        Assert.Contains("Motion.Enter(ResourceList);", View("ResourceControlPage.xaml.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void Option_filters_hide_what_was_asked_and_never_hide_held_items()
    {
        var prefs = new UiSettings { HideMsiApps = true };
        Assert.True(Niskala.UI.ViewModels.AppsViewModel.SourceShown(isStore: false, isMsi: false, prefs));
        Assert.False(Niskala.UI.ViewModels.AppsViewModel.SourceShown(isStore: false, isMsi: true, prefs));
        Assert.True(Niskala.UI.ViewModels.AppsViewModel.SourceShown(isStore: true, isMsi: false, prefs));
        Assert.False(Niskala.UI.ViewModels.AppsViewModel.SourceShown(isStore: true, isMsi: false, prefs with { HideStoreApps = true }));

        string windows = @"C:\Windows";
        Niskala.Optimizer.Resources.ResourceItem system = Resource("Defender", "Microsoft Corporation", @"C:\Windows\System32\svc.exe");
        Niskala.Optimizer.Resources.ResourceItem tool = Resource("Tool", "Contoso", @"C:\Program Files\Contoso\tool.exe");
        Niskala.Optimizer.Resources.ResourceItem lookalike = Resource("Look", "Contoso", @"C:\WindowsApps\look.exe");
        Assert.False(Niskala.UI.ViewModels.ResourcesViewModel.Keep(system, hideMicrosoft: true, hideWindows: false, windows));
        Assert.False(Niskala.UI.ViewModels.ResourcesViewModel.Keep(system with { Publisher = null }, hideMicrosoft: false, hideWindows: true, windows));
        Assert.True(Niskala.UI.ViewModels.ResourcesViewModel.Keep(tool, hideMicrosoft: true, hideWindows: true, windows));
        Assert.True(Niskala.UI.ViewModels.ResourcesViewModel.Keep(lookalike, hideMicrosoft: false, hideWindows: true, windows));
        Assert.True(Niskala.UI.ViewModels.ResourcesViewModel.Keep(system, hideMicrosoft: false, hideWindows: false, windows));

        var busy = new Niskala.Optimizer.Processes.ProcessCandidate(10, "busy", null, true, 30, Niskala.Optimizer.Processes.ProcessRefusal.None);
        var locked = new Niskala.Optimizer.Processes.ProcessCandidate(11, "locked", null, false, 0, Niskala.Optimizer.Processes.ProcessRefusal.Critical);
        Assert.False(Niskala.UI.ViewModels.SuspendViewModel.Keep(busy, idleOnly: true, hideProtected: false, held: false));
        Assert.True(Niskala.UI.ViewModels.SuspendViewModel.Keep(busy, idleOnly: false, hideProtected: true, held: false));
        Assert.False(Niskala.UI.ViewModels.SuspendViewModel.Keep(locked, idleOnly: false, hideProtected: true, held: false));
        Assert.True(Niskala.UI.ViewModels.SuspendViewModel.Keep(locked, idleOnly: true, hideProtected: true, held: true));
    }

    [Fact]
    public void Saved_option_defaults_keep_today_behaviour_and_feed_the_pages()
    {
        var fresh = new UiSettings();
        Assert.False(fresh.SkipRestorePoints || fresh.SkipSafeModeDrivers || fresh.HideRegistryApps || fresh.HideMsiApps || fresh.HideStoreApps);
        Assert.False(fresh.SkipFolderSizes || fresh.HideMicrosoftResources || fresh.HideWindowsResources || fresh.HideProtectedProcesses || fresh.ResumeOnExit);

        Assert.Equal(2, Regex.Count(Repo.Read("src", "Niskala.UI", "ViewModels", "CleanerViewModels.cs"), "CreateRestorePoint \\{ get; set; \\} = !AppPrefs.Current.SkipRestorePoints;"));
        Assert.Contains("CreateRestorePoint { get; set; } = !AppPrefs.Current.SkipRestorePoints;", Repo.Read("src", "Niskala.UI", "ViewModels", "IntegrityViewModel.cs"), StringComparison.Ordinal);
        Assert.Contains("bool safeMode = !Settings.SkipSafeModeDrivers && SystemDisplay.Instance.BootMode != BootMode.Normal;", Repo.Read("src", "Niskala.UI", "App.xaml.cs"), StringComparison.Ordinal);
        Assert.Contains("if (AppPrefs.Current.ResumeOnExit)", Repo.Read("src", "Niskala.UI", "ViewModels", "SuspendViewModel.cs"), StringComparison.Ordinal);
        Assert.Contains("if (AppPrefs.Current.SkipFolderSizes)", Repo.Read("src", "Niskala.UI", "ViewModels", "AppsViewModel.cs"), StringComparison.Ordinal);
    }

    private static Niskala.Optimizer.Resources.ResourceItem Resource(string name, string? publisher, string program) => new()
    {
        Kind = Niskala.Optimizer.Resources.ResourceKind.RunEntry,
        Name = name,
        Id = name,
        Target = program,
        Location = @"HKCU\Software\Microsoft\Windows\CurrentVersion\Run",
        Program = program,
        Publisher = publisher,
    };

    [Fact]
    public void A_wrap_line_never_runs_past_the_available_width()
    {
        (double, double)[] options = [(260, 32), (240, 40), (210, 32), (230, 32)];

        FlowResult wide = FlowLayout.Wrap(options, 1200, 20, 6);
        FlowResult narrow = FlowLayout.Wrap(options, 560, 20, 6);

        Assert.All(wide.Slots, s => Assert.Equal(0d, s.Y));
        Assert.All(narrow.Slots, s => Assert.True(s.Right <= 560, $"{s.Right}"));
        Assert.Equal([0d, 0d, 46d, 46d], narrow.Slots.Select(s => s.Y));
        Assert.Equal(40d, narrow.Slots[0].Height);
        Assert.Equal(78d, narrow.Height);
        Assert.True(wide.Width <= 1200);
    }

    [Fact]
    public void An_item_wider_than_the_line_is_narrowed_to_fit_and_put_on_its_own_line()
    {
        FlowResult flow = FlowLayout.Wrap([(100, 20), (900, 30), (100, 20)], 400, 8, 4);

        Assert.Equal(new FlowSlot(0, 24, 400, 30), flow.Slots[1]);
        Assert.Equal(58d, flow.Slots[2].Y);
        Assert.All(flow.Slots, s => Assert.True(s.Right <= 400));
    }

    [Fact]
    public void Two_option_columns_split_the_list_in_reading_order_and_share_the_width()
    {
        double width = FlowLayout.ColumnWidth(500, 2, 16);
        FlowResult flow = FlowLayout.Columns([28, 28, 44, 28, 28, 28, 28, 28], 2, width, 16, 2);

        Assert.Equal(242d, width);
        Assert.Equal([0d, 0d, 0d, 0d, 258d, 258d, 258d, 258d], flow.Slots.Select(s => s.X));
        Assert.Equal([0d, 30d, 60d, 106d], flow.Slots.Take(4).Select(s => s.Y));
        Assert.Equal(134d, flow.Height);
        Assert.Equal(500d, flow.Width);
        Assert.All(flow.Slots, s => Assert.True(s.Right <= 500));
    }

    [Fact]
    public void An_odd_list_and_an_unbounded_width_still_lay_out()
    {
        FlowResult odd = FlowLayout.Columns([10, 10, 10], 2, 50, 4, 0);
        Assert.Equal([0d, 0d, 54d], odd.Slots.Select(s => s.X));
        Assert.Equal(20d, odd.Height);
        Assert.Equal(double.PositiveInfinity, FlowLayout.ColumnWidth(double.PositiveInfinity, 2, 8));
        Assert.Equal(0d, FlowLayout.Columns([], 2, 50, 4, 0).Width);
        Assert.Equal(0d, FlowLayout.Wrap([], 300, 4, 4).Height);
    }
}
