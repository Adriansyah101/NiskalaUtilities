using System.Text.Json;
using System.Text.Json.Serialization;
using Niskala.Guardian.Registry;
using Niskala.Scanner.Leftovers;

namespace Niskala.Cleaner.Registry;

public sealed record RegistryExclusion
{
    public IntegrityIssueKind Kind { get; init; }

    public string Path { get; init; } = string.Empty;

    public string? ValueName { get; init; }

    public string? Target { get; init; }

    public DateTimeOffset Added { get; init; }

    public bool IsValid => Path is { Length: > 0 } && Enum.IsDefined(Kind);

    public static RegistryExclusion For(IntegrityIssue issue, DateTimeOffset added)
    {
        ArgumentNullException.ThrowIfNull(issue);
        return new RegistryExclusion { Kind = issue.Kind, Path = issue.Path, ValueName = issue.ValueName, Target = issue.Target, Added = added };
    }

    public bool Matches(IntegrityIssue issue)
    {
        ArgumentNullException.ThrowIfNull(issue);
        return issue.Kind == Kind
            && string.Equals(issue.Path, Path, StringComparison.OrdinalIgnoreCase)
            && string.Equals(issue.ValueName ?? string.Empty, ValueName ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    }
}

public sealed class RegistryExclusionStore(string file)
{
    public const string FileName = "registry-exclusions.json";

    private readonly Lock _gate = new();

    public static string DefaultFile =>
        System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Niskala", FileName);

    public string File => file;

    public IReadOnlyList<RegistryExclusion> Load()
    {
        lock (_gate)
        {
            return Read();
        }
    }

    public bool Add(IntegrityIssue issue, DateTimeOffset added)
    {
        ArgumentNullException.ThrowIfNull(issue);
        lock (_gate)
        {
            List<RegistryExclusion> current = [.. Read()];
            if (current.Any(e => e.Matches(issue)))
            {
                return false;
            }

            current.Add(RegistryExclusion.For(issue, added));
            Write(current);
            return true;
        }
    }

    public bool Remove(RegistryExclusion exclusion)
    {
        ArgumentNullException.ThrowIfNull(exclusion);
        lock (_gate)
        {
            List<RegistryExclusion> current = [.. Read()];
            int removed = current.RemoveAll(e => e.Kind == exclusion.Kind
                && string.Equals(e.Path, exclusion.Path, StringComparison.OrdinalIgnoreCase)
                && string.Equals(e.ValueName ?? string.Empty, exclusion.ValueName ?? string.Empty, StringComparison.OrdinalIgnoreCase));
            if (removed == 0)
            {
                return false;
            }

            if (current.Count == 0)
            {
                System.IO.File.Delete(file);
            }
            else
            {
                Write(current);
            }

            return true;
        }
    }

    public int Clear()
    {
        lock (_gate)
        {
            int count = Read().Count;
            if (System.IO.File.Exists(file))
            {
                System.IO.File.Delete(file);
            }

            return count;
        }
    }

    public static IReadOnlyList<IntegrityIssue> Without(IEnumerable<IntegrityIssue> issues, IReadOnlyList<RegistryExclusion> exclusions)
    {
        ArgumentNullException.ThrowIfNull(issues);
        ArgumentNullException.ThrowIfNull(exclusions);
        return [.. issues.Where(i => !exclusions.Any(e => e.Matches(i)))];
    }

    private List<RegistryExclusion> Read()
    {
        if (!System.IO.File.Exists(file))
        {
            return [];
        }

        try
        {
            using FileStream stream = System.IO.File.OpenRead(file);
            List<RegistryExclusion>? read = JsonSerializer.Deserialize(stream, RegistryExclusionJsonContext.Default.ListRegistryExclusion);
            return [.. (read ?? []).Where(e => e is not null && e.IsValid)];
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private void Write(List<RegistryExclusion> exclusions)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file)!);
        string temp = $"{file}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (FileStream stream = System.IO.File.Create(temp))
            {
                JsonSerializer.Serialize(stream, exclusions, RegistryExclusionJsonContext.Default.ListRegistryExclusion);
            }

            System.IO.File.Move(temp, file, overwrite: true);
        }
        finally
        {
            System.IO.File.Delete(temp);
        }
    }
}

public static class RegistryEditorPath
{
    public const string ComputerPrefix = @"Computer\";

    public static string? LastKey(IntegrityIssue issue)
    {
        ArgumentNullException.ThrowIfNull(issue);
        if (issue.ItemKind == LeftoverKind.FirewallRule)
        {
            return null;
        }

        try
        {
            return ComputerPrefix + RegFile.KeyName(issue.Path);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    public static string CopyText(IntegrityIssue issue)
    {
        ArgumentNullException.ThrowIfNull(issue);
        return issue.ValueName is { Length: > 0 } value ? $@"{issue.Path}\{value}" : issue.Path;
    }
}

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true)]
[JsonSerializable(typeof(List<RegistryExclusion>))]
internal sealed partial class RegistryExclusionJsonContext : JsonSerializerContext;
