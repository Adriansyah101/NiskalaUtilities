using Niskala.Cleaner.Browsers;
using Niskala.Cleaner.Rules;

namespace Niskala.Cleaner.Tests;

public sealed class BrowserProgramTests
{
    private static readonly CleanRuleCatalog Shipped = CleanRuleCatalog.Load(Path.Combine(AppContext.BaseDirectory, CleanRuleCatalog.FolderName));

    private static BrowserDefinition Browser(string id, string process, params ProgramLocation[] programs) => new()
    {
        Id = id,
        Name = id,
        Engine = BrowserEngine.Chromium,
        Processes = [process],
        UserData = [new LocationDefinition { Root = CleanRoot.LocalAppData, Path = $@"Vendor\{id}\User Data" }],
        Programs = programs,
    };

    private static ProgramLocation At(ProgramRoot root, string path) => new() { Root = root, Path = path };

    private static BrowserDefinition[] ShippedBrowsers() =>
        [.. Shipped.Rules.Select(r => r.Browser).OfType<BrowserDefinition>().DistinctBy(b => b.Id)];

    [Fact]
    public void Candidates_come_from_program_folders_then_the_user_data_parent_then_app_paths()
    {
        using var scratch = new ScratchFolder();
        var environment = new FakeCleanEnvironment(scratch);
        var locator = new FakeLocator(scratch);
        locator.Registered["alpha.exe"] = [@"""C:\Registered\alpha.exe"""];
        BrowserDefinition alpha = Browser("alpha", "alpha", At(ProgramRoot.ProgramFiles, @"Alpha\alpha.exe"), At(ProgramRoot.LocalAppData, @"Programs\Alpha\alpha.exe"));

        string[] candidates = [.. BrowserPrograms.Candidates(alpha, environment, locator)];

        Assert.Equal(
            [
                Path.Combine(scratch.Root, "ProgramFiles", @"Alpha\alpha.exe"),
                Path.Combine(scratch.Root, "LocalAppData", @"Programs\Alpha\alpha.exe"),
                Path.Combine(environment.Folder(CleanRoot.LocalAppData), @"Vendor\alpha", BrowserPrograms.ApplicationFolder, "alpha.exe"),
                @"C:\Registered\alpha.exe",
            ],
            candidates);
    }

    [Fact]
    public void The_first_existing_program_wins()
    {
        using var scratch = new ScratchFolder();
        var environment = new FakeCleanEnvironment(scratch);
        var locator = new FakeLocator(scratch);
        BrowserDefinition alpha = Browser("alpha", "alpha", At(ProgramRoot.ProgramFiles, @"Alpha\alpha.exe"));

        Assert.Null(BrowserPrograms.Find(alpha, environment, locator));
        Assert.False(BrowserPrograms.IsInstalled(alpha, environment, locator));

        string parent = scratch.File(@"LocalAppData\Vendor\alpha\Application\alpha.exe");
        Assert.Equal(parent, BrowserPrograms.Find(alpha, environment, locator));

        string installed = scratch.File(@"ProgramFiles\Alpha\alpha.exe");
        Assert.Equal(installed, BrowserPrograms.Find(alpha, environment, locator));
        Assert.True(BrowserPrograms.IsInstalled(alpha, environment, locator));
        Assert.False(Directory.Exists(Path.Combine(environment.Folder(CleanRoot.LocalAppData), @"Vendor\alpha\User Data")));
    }

    [Fact]
    public void App_paths_count_only_for_a_real_exe_and_only_when_the_process_is_not_shared()
    {
        using var scratch = new ScratchFolder();
        var environment = new FakeCleanEnvironment(scratch);
        var locator = new FakeLocator(scratch);
        string registered = scratch.File(@"Elsewhere\beta.exe");
        string text = scratch.File(@"Elsewhere\beta.txt");
        locator.Registered["beta.exe"] = ["beta.exe", text, registered];
        BrowserDefinition beta = Browser("beta", "beta");
        BrowserDefinition betaPlus = Browser("beta-plus", "beta");

        Assert.Equal(registered, BrowserPrograms.Find(beta, environment, locator));

        IReadOnlySet<string> shared = BrowserPrograms.SharedProcesses([beta, betaPlus, beta]);
        Assert.Equal(["beta"], shared);
        Assert.Null(BrowserPrograms.Find(betaPlus, environment, locator, shared));
        Assert.False(BrowserPrograms.IsInstalled(betaPlus, environment, locator, shared));
    }

    [Fact]
    public void Every_shipped_browser_names_program_locations_for_its_own_exe()
    {
        Assert.Empty(Shipped.Problems);
        BrowserDefinition[] browsers = ShippedBrowsers();
        Assert.Contains(browsers, b => b.Id == "brave");
        Assert.All(browsers, b =>
        {
            Assert.NotEmpty(b.Programs);
            Assert.All(b.Programs, p => Assert.Contains(Path.GetFileNameWithoutExtension(p.Path), b.Processes, StringComparer.OrdinalIgnoreCase));
        });
        Assert.Equal(["opera"], BrowserPrograms.SharedProcesses(browsers));
    }

    [Theory]
    [InlineData(@"..\\x.exe")]
    [InlineData(@"C:\\Tools\\x.exe")]
    [InlineData(@"Tools\\x.txt")]
    [InlineData("")]
    public void A_program_location_must_be_a_relative_path_to_an_exe(string path)
    {
        string json = $$"""
            {
              "schemaVersion": 1,
              "browsers": [ { "id": "alpha", "name": "Alpha", "engine": "chromium", "processes": ["alpha"], "userData": [ { "root": "localAppData", "path": "Alpha" } ],
                              "programs": [ { "root": "programFiles", "path": "{{path}}" } ] } ],
              "engines": [ { "engine": "chromium", "profileMarker": "Preferences", "items": [ { "id": "cache", "category": "browserCache", "name": { "en": "Cache", "id": "Cache" }, "targets": [ { "path": "Cache" } ] } ] } ]
            }
            """;

        CleanRuleCatalog catalog = CleanRuleCatalog.Parse([("b.json", json)]);

        Assert.Contains(catalog.Problems, p => p.Message.Contains("is not a relative path to an .exe", StringComparison.Ordinal));
    }

    [Fact]
    public void Old_servicing_logs_fill_the_logs_section()
    {
        CleanRule logs = Shipped.Rules.Single(r => r.Id == "windows.servicing-logs");

        Assert.Equal(CleanCategory.LogFiles, logs.Category);
        Assert.Equal(RuleSection.Logs, RuleSections.Of(logs));
        Assert.True(logs.Quick);
        Assert.True(logs.RequiresElevation);
        Assert.Equal(TimeSpan.FromDays(7), logs.MinimumAge);
        Assert.True(RuleSections.IsSafeCache(logs));
    }

    [Fact]
    public void The_guard_lets_the_servicing_log_rule_reach_its_two_folders()
    {
        using var scratch = new ScratchFolder();
        var environment = new FakeCleanEnvironment(scratch);
        string windows = environment.Folder(CleanRoot.Windows);

        string[] carved = [.. CleanerGuard.CacheCarveOuts(environment).Select(l => l.Path)];

        Assert.Contains(Path.Combine(windows, @"Logs\CBS"), carved);
        Assert.Contains(Path.Combine(windows, @"Logs\DISM"), carved);
        Assert.DoesNotContain(Path.Combine(windows, "Logs"), carved);
    }

    private sealed class FakeLocator(ScratchFolder scratch) : IProgramLocator
    {
        public Dictionary<string, string[]> Registered { get; } = new(StringComparer.OrdinalIgnoreCase);

        public string? Resolve(ProgramRoot root) => Path.Combine(scratch.Root, root.ToString());

        public IReadOnlyList<string> AppPaths(string executable) => Registered.TryGetValue(executable, out string[]? paths) ? paths : [];
    }
}
