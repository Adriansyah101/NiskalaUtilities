using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Win32;
using Niskala.Guardian.Cleanup;
using Niskala.Guardian.Journal;
using Niskala.Host;
using Niskala.Interop.Processes;
using Niskala.Interop.Shell;
using Niskala.Tracker;
using Niskala.Tracker.Launching;
using Niskala.Tracker.Logs;
using Niskala.Tracker.Rollback;
using Niskala.Tracker.Tracing;
using Niskala.UI.Services;

namespace Niskala.UI.ViewModels;

public sealed record ChangeRow(string Glyph, string Path, string Change);

public sealed class LogItem(InstallLog log)
{
    public InstallLog Log { get; } = log;

    public string Id => Log.Id;

    public string Name => Log.Name;

    public string When => Format.When(Log.StartedAt);

    public string Counts => Strings.Current.LogCounts(Log.Files.Count, Log.Keys.Count, Log.Values.Count);

    public bool IsRolledBack => Log.RolledBackAt is not null;
}

public sealed partial class TrackerViewModel : ObservableObject
{
    private static readonly TimeSpan WatchInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan CloseWait = TimeSpan.FromSeconds(5);

    private readonly UiServices _services;
    private readonly InstallLogStore _store;
    private CancellationTokenSource? _finish;
    private CancellationTokenSource? _abandon;
    private LogRollback? _rollback;
    private RollbackPlan? _plan;
    private readonly HashSet<string> _dismissed = new(StringComparer.OrdinalIgnoreCase);
    private DispatcherQueueTimer? _watchTimer;
    private InstallerWatch? _watch;
    private bool _polling;

    internal TrackerViewModel(UiServices services)
    {
        _services = services;
        _store = services.Host.CreateInstallLogStore();
    }

    public ProcessRowCollection Processes { get; } = [];

    public LogItemCollection Logs { get; } = [];

    public LeftoverReviewViewModel Review { get; } = new();

    public Strings S => Strings.Current;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RecordCommand))]
    public partial string InstallerPath { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Arguments { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Name { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyCanExecuteChangedFor(nameof(RecordCommand))]
    public partial bool IsRecording { get; set; }

    [ObservableProperty]
    public partial string Stage { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection), nameof(Changes), nameof(Notes), nameof(Summary))]
    [NotifyPropertyChangedFor(nameof(CountAll), nameof(CountCreated), nameof(CountModified), nameof(CountDeleted), nameof(CountRegistry))]
    public partial LogItem? Selected { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Changes), nameof(IsFilterAll), nameof(IsFilterCreated), nameof(IsFilterModified), nameof(IsFilterDeleted), nameof(IsFilterRegistry))]
    public partial ChangeFilter Filter { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Changes))]
    public partial string ChangeQuery { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDetected), nameof(DetectedText))]
    public partial InstallerCandidate? Detected { get; set; }

    [ObservableProperty]
    public partial bool ShowReview { get; set; }

    [ObservableProperty]
    public partial TextList Kept { get; set; } = [];

    [ObservableProperty]
    public partial string Result { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Error { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    public bool IsIdle => !IsRecording;

    public bool HasSelection => Selected is not null;

    public bool HasLogs => Logs.Count > 0;

    public string Summary => Selected?.Log is { } log
        ? S.LogSummary(log.Installer, log.Processes.Count, log.Statistics?.EventsSeen ?? 0, log.Filtered.Values.Sum())
        : string.Empty;

    public TextList Notes => [.. Selected?.Log.Notes ?? []];

    public ChangeList Changes => Selected?.Log is not { } log ? [] : [.. ChangeLogFilter.Apply(log, Filter, ChangeQuery).Select(Row)];

    public bool IsFilterAll => Filter == ChangeFilter.All;

    public bool IsFilterCreated => Filter == ChangeFilter.Created;

    public bool IsFilterModified => Filter == ChangeFilter.Modified;

    public bool IsFilterDeleted => Filter == ChangeFilter.Deleted;

    public bool IsFilterRegistry => Filter == ChangeFilter.Registry;

    public int CountAll => CountOf(ChangeFilter.All);

    public int CountCreated => CountOf(ChangeFilter.Created);

    public int CountModified => CountOf(ChangeFilter.Modified);

    public int CountDeleted => CountOf(ChangeFilter.Deleted);

    public int CountRegistry => CountOf(ChangeFilter.Registry);

    public bool HasDetected => Detected is not null;

    public string DetectedText => Detected is { } detected ? S.InstallerDetectedBody(detected.Name, detected.ImagePath) : string.Empty;

    public void SetFilter(ChangeFilter filter) => Filter = filter;

    private int CountOf(ChangeFilter filter) => Selected?.Log is { } log ? ChangeLogFilter.Count(ChangeLogFilter.Entries(log), filter) : 0;

    private ChangeRow Row(ChangeEntry entry) => entry.Subject switch
    {
        ChangeSubject.Folder => new ChangeRow("", entry.Path, S.Change(entry.Change)),
        ChangeSubject.File => new ChangeRow("", entry.Path, S.Change(entry.Change)),
        ChangeSubject.RegistryKey => new ChangeRow("", entry.Path, S.Change(entry.Change)),
        ChangeSubject.RegistryValue => new ChangeRow("", $"{entry.Path} → {(string.IsNullOrEmpty(entry.ValueName) ? S.DefaultValue : entry.ValueName)}", S.Change(entry.Change) + (entry.RevertOnly ? $" · {S.RevertOnly}" : string.Empty)),
        _ => new ChangeRow("", entry.Path, S.Change(ChangeKind.Created)),
    };

    public void Refresh()
    {
        string? selected = Selected?.Id;
        Logs.Clear();
        foreach (InstallLog log in _store.List())
        {
            Logs.Add(new LogItem(log));
        }

        Selected = Logs.FirstOrDefault(l => l.Id == selected) ?? Logs.FirstOrDefault();
        OnPropertyChanged(nameof(HasLogs));
    }

    [RelayCommand]
    private void Browse()
    {
        if (Pickers.Installer() is { } file)
        {
            InstallerPath = file;
            if (Name.Length == 0)
            {
                Name = Path.GetFileNameWithoutExtension(file);
            }
        }
    }

    public void TrackFromShell(string installer)
    {
        ArgumentException.ThrowIfNullOrEmpty(installer);
        _services.Navigate(Section.Tracker);
        if (IsRecording)
        {
            return;
        }

        InstallerPath = installer;
        Arguments = string.Empty;
        Name = Path.GetFileNameWithoutExtension(installer);
        if (RecordCommand.CanExecute(null))
        {
            RecordCommand.Execute(null);
        }
    }

    public bool ExplorerMenu
    {
        get
        {
            try
            {
                return ExplorerTrackVerb.IsRegistered(Registry.CurrentUser, TrackVerbExecutable);
            }
            catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
            {
                return false;
            }
        }

        set
        {
            try
            {
                if (value)
                {
                    ExplorerTrackVerb.Register(Registry.CurrentUser, TrackVerbExecutable, S.TrackVerbLabel);
                }
                else
                {
                    ExplorerTrackVerb.Unregister(Registry.CurrentUser);
                }
            }
            catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
            {
                Error = ex.Message;
            }

            OnPropertyChanged();
        }
    }

    public bool WatchInstallers
    {
        get => Application.Current is not App app || !app.Settings.SkipInstallerWatch;
        set
        {
            if (Application.Current is App app && app.Settings.SkipInstallerWatch == value)
            {
                app.Update(app.Settings with { SkipInstallerWatch = !value });
            }

            if (value)
            {
                StartInstallerWatch();
            }
            else
            {
                StopInstallerWatch();
                Detected = null;
            }

            OnPropertyChanged();
        }
    }

    private static string TrackVerbExecutable => LaunchRouting.LauncherExecutable;

    public void StartInstallerWatch()
    {
        if (_watchTimer is not null)
        {
            return;
        }

        _watch = new InstallerWatch(WatchRoots.ForCurrentUser(KnownFolders.Find), Environment.ProcessId);
        _watchTimer = _services.Dispatcher.CreateTimer();
        _watchTimer.Interval = WatchInterval;
        _watchTimer.Tick += async (_, _) => await PollInstallersAsync();
        _watchTimer.Start();
    }

    public void StopInstallerWatch()
    {
        _watchTimer?.Stop();
        _watchTimer = null;
        _watch = null;
    }

    private async Task PollInstallersAsync()
    {
        if (_polling || _watch is not { } watch)
        {
            return;
        }

        _polling = true;
        try
        {
            IReadOnlyList<InstallerCandidate> found = await Task.Run(() => ProcessNative.TrySnapshot(out List<ProcessEntry> processes) == ProcessNative.ErrorSuccess
                ? watch.Next(processes, ProcessNative.TryGetImagePath, DateTimeOffset.Now)
                : []);
            if (!IsRecording && Detected is null && found.LastOrDefault(c => !_dismissed.Contains(c.ImagePath)) is { } candidate)
            {
                Detected = candidate;
            }
        }
        finally
        {
            _polling = false;
        }
    }

    [RelayCommand]
    private void DismissDetected()
    {
        if (Detected is { } detected)
        {
            _dismissed.Add(detected.ImagePath);
        }

        Detected = null;
    }

    [RelayCommand]
    private async Task RecordDetectedAsync()
    {
        if (Detected is not { } detected)
        {
            return;
        }

        Detected = null;
        if (IsRecording)
        {
            _services.Navigate(Section.Tracker);
            return;
        }

        await Task.Run(() => CloseInstaller(detected));
        TrackFromShell(detected.ImagePath);
    }

    private static void CloseInstaller(InstallerCandidate candidate)
    {
        if (!string.Equals(ProcessNative.TryGetImagePath(candidate.ProcessId), candidate.ImagePath, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        try
        {
            using var process = System.Diagnostics.Process.GetProcessById(candidate.ProcessId);
            if (process.CloseMainWindow() && process.WaitForExit(CloseWait))
            {
                return;
            }

            process.Kill(entireProcessTree: true);
            process.WaitForExit(CloseWait);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
        {
        }
    }

    public void BrowseAndShow()
    {
        _services.Navigate(Section.Tracker);
        Browse();
    }

    private bool CanRecord() => !IsRecording && File.Exists(InstallerPath);

    [RelayCommand(CanExecute = nameof(CanRecord))]
    private async Task RecordAsync()
    {
        Error = string.Empty;
        Result = string.Empty;
        Processes.Clear();
        IsRecording = true;
        Stage = S.TrackerStarting;
        _finish = new CancellationTokenSource();
        _abandon = new CancellationTokenSource();
        var request = new TrackRequest(InstallerPath, Arguments.Length == 0 ? null : Arguments, Name.Length == 0 ? Path.GetFileNameWithoutExtension(InstallerPath) : Name);
        var progress = new Progress<TrackProgress>(OnProgress);
        CancellationToken finish = _finish.Token;
        CancellationToken abandon = _abandon.Token;
        try
        {
            InstallTracker tracker = _services.Host.CreateInstallTracker();
            InstallLog log = await Task.Run(() => tracker.RunAsync(request, progress, finish, abandon));
            Result = S.LogSaved(log.Files.Count, log.Keys.Count, log.Values.Count);
            Refresh();
            Selected = Logs.FirstOrDefault(l => l.Id == log.Id);
            await _services.Apps.LoadAsync();
        }
        catch (OperationCanceledException)
        {
            Result = S.RecordingAbandoned;
        }
        catch (TrackerUnavailableException ex)
        {
            Error = ex.Message;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            Error = ex.Message;
        }
        finally
        {
            IsRecording = false;
            Stage = string.Empty;
            _finish.Dispose();
            _abandon.Dispose();
            _finish = null;
            _abandon = null;
        }
    }

    [RelayCommand]
    private void FinishNow() => TaskViewModel.Stop(_finish);

    [RelayCommand]
    private void Abandon() => TaskViewModel.Stop(_abandon);

    [RelayCommand]
    private async Task PlanRollbackAsync()
    {
        if (Selected?.Log is not { } log)
        {
            return;
        }

        Error = string.Empty;
        Result = string.Empty;
        IsBusy = true;
        try
        {
            _rollback = _services.Host.CreateLogRollback(_services.Host.CreateLeftoverCleaner());
            LogRollback rollback = _rollback;
            _plan = await Task.Run(() => rollback.Plan(log));
            Review.Load(_plan.Items, _ => true);
            Kept = [.. _plan.Warnings, .. _plan.Kept, .. _plan.Reverts.Select(r => S.WillWriteBack(r.Key, r.Previous.Name))];
            ShowReview = true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Error = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task RollBackAsync()
    {
        if (_plan is not { } plan || _rollback is not { } rollback)
        {
            return;
        }

        RollbackPlan picked = plan with { Items = Review.Checked };
        var options = new CleanOptions { Permanent = Review.Permanent };
        ShowReview = false;
        IsBusy = true;
        try
        {
            CleanResult result = await Task.Run(() => rollback.ExecuteAsync(picked, options));
            Result = S.CleanSummary(
                Count(result, RemovalStatus.Removed),
                Count(result, RemovalStatus.ScheduledAtReboot),
                Count(result, RemovalStatus.Skipped),
                Count(result, RemovalStatus.Failed),
                Count(result, RemovalStatus.Reverted));
            Refresh();
            _services.History.Invalidate();
            await _services.Apps.LoadAsync();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Error = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void CancelRollback() => ShowReview = false;

    [RelayCommand]
    private void DeleteLog()
    {
        if (Selected is { } item && _store.Delete(item.Id))
        {
            Logs.Remove(item);
            Selected = Logs.FirstOrDefault();
            OnPropertyChanged(nameof(HasLogs));
        }
    }

    private void OnProgress(TrackProgress progress)
    {
        Stage = S.Recording(progress.Stage);
        if (progress.Process is not { } process)
        {
            return;
        }

        if (Processes.FirstOrDefault(p => p.Id == process.Id) is { } row)
        {
            row.Exited = process.ExitedAt is not null;
            return;
        }

        Processes.Add(new ProcessRow(process.Id, process.ImagePath, process.Adopted) { Exited = process.ExitedAt is not null });
    }

    private static int Count(CleanResult result, RemovalStatus status) => result.Transaction.Items.Count(i => i.Status == status);
}
