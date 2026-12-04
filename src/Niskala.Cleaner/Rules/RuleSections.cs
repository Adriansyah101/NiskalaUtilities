namespace Niskala.Cleaner.Rules;

public enum RuleSection
{
    TemporaryAndCaches,
    CrashesAndReports,
    UpdateAndDelivery,
    Logs,
    Browser,
}

public enum PersonalTrace
{
    None,
    History,
    SignIn,
    OpenTabs,
}

public static class RuleSections
{
    public static IReadOnlyList<RuleSection> SystemOrder { get; } = [RuleSection.TemporaryAndCaches, RuleSection.CrashesAndReports, RuleSection.UpdateAndDelivery, RuleSection.Logs];

    public static RuleSection Of(CleanRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        return rule.Browser is not null ? RuleSection.Browser : rule.Category switch
        {
            CleanCategory.CrashDumps or CleanCategory.ErrorReports => RuleSection.CrashesAndReports,
            CleanCategory.DeliveryOptimization => RuleSection.UpdateAndDelivery,
            CleanCategory.LogFiles => RuleSection.Logs,
            _ => RuleSection.TemporaryAndCaches,
        };
    }

    public static string Key(CleanRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        return rule.Browser is { } browser ? $"browser.{browser.Id}" : Of(rule).ToString();
    }

    public static PersonalTrace TraceOf(CleanRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        return rule.Category switch
        {
            CleanCategory.BrowserHistory or CleanCategory.BrowserForms => PersonalTrace.History,
            CleanCategory.BrowserCookies => PersonalTrace.SignIn,
            CleanCategory.BrowserSessions => PersonalTrace.OpenTabs,
            _ => PersonalTrace.None,
        };
    }

    public static bool IsSafeCache(CleanRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        return rule.Action == RuleAction.Delete && TraceOf(rule) == PersonalTrace.None;
    }
}
