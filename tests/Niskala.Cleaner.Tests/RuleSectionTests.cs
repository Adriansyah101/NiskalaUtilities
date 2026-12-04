using Niskala.Cleaner.Browsers;
using Niskala.Cleaner.Rules;
using Niskala.Cleaner.Scanning;

namespace Niskala.Cleaner.Tests;

public sealed class RuleSectionTests
{
    private static readonly CleanRuleCatalog Shipped = CleanRuleCatalog.Load(Path.Combine(AppContext.BaseDirectory, CleanRuleCatalog.FolderName));

    private const string Rules = """
        {
          "schemaVersion": 1,
          "browsers": [
            { "id": "alpha", "name": "Alpha", "engine": "chromium", "processes": ["alpha"], "userData": [ { "root": "localAppData", "path": "Alpha\\User Data" } ] },
            { "id": "beta", "name": "Beta", "engine": "chromium", "processes": ["beta"], "userData": [ { "root": "localAppData", "path": "Beta\\User Data" } ] }
          ],
          "engines": [
            {
              "engine": "chromium", "profileMarker": "Preferences",
              "items": [ { "id": "cache", "category": "browserCache", "name": { "en": "Cache", "id": "Cache" }, "quick": true, "targets": [ { "path": "Cache" } ] } ]
            }
          ]
        }
        """;

    [Theory]
    [InlineData("windows.user-temp", RuleSection.TemporaryAndCaches)]
    [InlineData("windows.thumbnail-cache", RuleSection.TemporaryAndCaches)]
    [InlineData("windows.shell-web-cache", RuleSection.TemporaryAndCaches)]
    [InlineData("windows.crash-dumps", RuleSection.CrashesAndReports)]
    [InlineData("windows.kernel-dumps", RuleSection.CrashesAndReports)]
    [InlineData("windows.error-reports", RuleSection.CrashesAndReports)]
    [InlineData("windows.delivery-optimization", RuleSection.UpdateAndDelivery)]
    [InlineData("windows.servicing-logs", RuleSection.Logs)]
    [InlineData("browser.edge.cache", RuleSection.Browser)]
    [InlineData("browser.firefox.cookies", RuleSection.Browser)]
    public void Every_shipped_rule_lands_in_one_section(string id, RuleSection expected)
    {
        CleanRule rule = Shipped.Rules.Single(r => r.Id == id);

        Assert.Equal(expected, RuleSections.Of(rule));
        Assert.Equal(expected == RuleSection.Browser ? $"browser.{rule.Browser!.Id}" : expected.ToString(), RuleSections.Key(rule));
    }

    [Fact]
    public void The_shipped_catalog_fills_all_four_system_sections()
    {
        Assert.Empty(Shipped.Problems);
        Assert.All(RuleSections.SystemOrder, s => Assert.Contains(Shipped.Rules, r => r.Browser is null && RuleSections.Of(r) == s));
        Assert.Equal([RuleSection.TemporaryAndCaches, RuleSection.CrashesAndReports, RuleSection.UpdateAndDelivery, RuleSection.Logs], RuleSections.SystemOrder);
    }

    [Fact]
    public void Safe_caches_never_touch_history_cookies_sessions_or_form_data()
    {
        CleanRule[] safe = [.. Shipped.Rules.Where(RuleSections.IsSafeCache)];

        Assert.NotEmpty(safe);
        Assert.Contains(safe, r => r.Id == "windows.user-temp");
        Assert.Contains(safe, r => r.Id == "browser.chrome.cache");
        Assert.All(safe, r =>
        {
            Assert.Equal(PersonalTrace.None, RuleSections.TraceOf(r));
            Assert.Equal(RuleAction.Delete, r.Action);
            Assert.DoesNotContain(r.Category, new[] { CleanCategory.BrowserHistory, CleanCategory.BrowserCookies, CleanCategory.BrowserSessions, CleanCategory.BrowserForms });
        });
        Assert.DoesNotContain(safe, r => r.Category == CleanCategory.DatabaseCompaction);
    }

    [Theory]
    [InlineData(CleanCategory.BrowserHistory, PersonalTrace.History)]
    [InlineData(CleanCategory.BrowserForms, PersonalTrace.History)]
    [InlineData(CleanCategory.BrowserCookies, PersonalTrace.SignIn)]
    [InlineData(CleanCategory.BrowserSessions, PersonalTrace.OpenTabs)]
    [InlineData(CleanCategory.BrowserCache, PersonalTrace.None)]
    [InlineData(CleanCategory.TemporaryFiles, PersonalTrace.None)]
    public void History_and_sign_in_rules_carry_a_trace(CleanCategory category, PersonalTrace expected) =>
        Assert.Equal(expected, RuleSections.TraceOf(Fixtures.Rule("x") with { Category = category }));

    [Fact]
    public void A_browser_counts_as_installed_only_when_its_user_data_folder_exists()
    {
        using var scratch = new ScratchFolder();
        var environment = new FakeCleanEnvironment(scratch);
        CleanRuleCatalog catalog = CleanRuleCatalog.Parse([("b.json", Rules)]);
        scratch.Dir(@"LocalAppData\Alpha\User Data");
        BrowserDefinition alpha = catalog.Rules.First(r => r.Browser?.Id == "alpha").Browser!;
        BrowserDefinition beta = catalog.Rules.First(r => r.Browser?.Id == "beta").Browser!;

        Assert.True(BrowserProfiles.IsInstalled(alpha, environment));
        Assert.False(BrowserProfiles.IsInstalled(beta, environment));
    }

    [Fact]
    public void Locked_browsers_are_named_once_in_order_from_any_preview_list()
    {
        using var scratch = new ScratchFolder();
        var environment = new FakeCleanEnvironment(scratch);
        environment.Running.Add("alpha");
        environment.Running.Add("beta");
        scratch.File(@"LocalAppData\Beta\User Data\Default\Preferences");
        scratch.File(@"LocalAppData\Beta\User Data\Work\Preferences");
        scratch.File(@"LocalAppData\Alpha\User Data\Default\Preferences");
        CleanRuleCatalog catalog = CleanRuleCatalog.Parse([("b.json", Rules)]);

        IReadOnlyList<RulePreview> previews = new CleanScanner(environment).Preview(catalog.Rules, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(["Alpha", "Beta"], RulePreviews.LockedBrowsers(previews));
        Assert.Equal(["Alpha", "Beta"], RulePreviews.LockedBrowsers([.. previews, .. previews]));
        Assert.Empty(RulePreviews.LockedBrowsers([]));
    }

    [Fact]
    public void A_preview_lists_its_largest_files_first()
    {
        using var scratch = new ScratchFolder();
        var environment = new FakeCleanEnvironment(scratch);
        scratch.File(@"UserTemp\small.tmp", 10);
        scratch.File(@"UserTemp\big.tmp", 900);
        scratch.File(@"UserTemp\mid.tmp", 300);
        CleanRule rule = Fixtures.Rule("t", new TargetDefinition { Root = CleanRoot.UserTemp });

        RulePreview preview = new CleanScanner(environment).Preview(rule, TestContext.Current.CancellationToken);

        Assert.Equal(["big.tmp", "mid.tmp"], preview.Largest(2).Select(f => Path.GetFileName(f.Path)));
        Assert.Equal(3, preview.Largest(50).Count);
        Assert.Empty(preview.Largest(0));
        Assert.Equal(1210, RulePreviews.ReadyBytes([preview]));
        Assert.Equal(3, RulePreviews.ReadyCount([preview]));
    }

    [Fact]
    public void A_startup_item_knows_the_size_of_its_program()
    {
        using var scratch = new ScratchFolder();
        string program = scratch.File(@"Apps\tray.exe", 4096);

        Assert.Equal(4096, StartupHindrance.SizeOf(program));
        Assert.Null(StartupHindrance.SizeOf(Path.Combine(scratch.Root, "missing.exe")));
        Assert.Null(StartupHindrance.SizeOf("tray.exe"));
        Assert.Null(StartupHindrance.SizeOf(null));
        Assert.Null(new StartupHindrance("a", "A", "Run", Core.Models.BootImpact.High, null).ProgramBytes);
    }
}
