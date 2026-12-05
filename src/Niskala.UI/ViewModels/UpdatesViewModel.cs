using System.Net;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml;
using Niskala.UI.Services;
using Niskala.Updater;

namespace Niskala.UI.ViewModels;

public sealed partial class UpdatesViewModel : ObservableObject, IDisposable
{
    public const string NoVersion = "-";

    private readonly UiServices _services;
    private readonly Lazy<UpdateService> _updater;
    private readonly IReadOnlyList<ReleaseEntry> _bundled = ReleaseNotesParser.Parse(PatchNotes.Bundled());
    private CancellationTokenSource? _cancel;
    private UpdateCheck? _check;

    internal UpdatesViewModel(UiServices services)
    {
        _services = services;
        _updater = new Lazy<UpdateService>(services.Host.CreateUpdateService);
        ShowNotes();
    }

    public event Action? OfferReady;

    public event Action? ReviewRequested;

    public Strings S => Strings.Current;

    public UpdatePrompt Prompt { get; } = new();

    public bool ReviewPending { get; private set; }

    public string CurrentVersion => UpdateService.CurrentVersion.ToString();

    public string Copy => S.UpdateInstalledCopy(UpdateService.InstallRoot);

    public string ApplyLabel => S.UpdateRestart;

    public bool AutoCheck
    {
        get => Application.Current is App app && !app.Settings.SkipUpdateCheck;
        set
        {
            if (Application.Current is App app && app.Settings.SkipUpdateCheck == value)
            {
                app.Update(app.Settings with { SkipUpdateCheck = !value });
                OnPropertyChanged();
            }
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyCanExecuteChangedFor(nameof(CheckCommand), nameof(ApplyCommand))]
    public partial bool IsChecking { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyCanExecuteChangedFor(nameof(CheckCommand), nameof(ApplyCommand), nameof(CancelCommand))]
    public partial bool IsDownloading { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    public partial bool IsAvailable { get; set; }

    [ObservableProperty]
    public partial string Latest { get; set; } = NoVersion;

    [ObservableProperty]
    public partial string Status { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Page { get; set; } = string.Empty;

    [ObservableProperty]
    public partial double Percent { get; set; }

    [ObservableProperty]
    public partial string Progress { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Error { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Result { get; set; } = string.Empty;

    public bool IsIdle => !IsChecking && !IsDownloading;

    public ReleaseCardCollection History { get; } = [];

    [ObservableProperty]
    public partial ReleaseCard LatestCard { get; set; } = ReleaseCard.None;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNotes))]
    public partial bool ShowLatest { get; set; }

    public bool HasNotes => ShowLatest || History.Count > 0;

    public void CheckOnStart()
    {
        if (AutoCheck)
        {
            _ = RunCheckAsync(quiet: true);
        }
    }

    public void Respond(UpdatePromptChoice choice)
    {
        Prompt.Close(choice);
        if (choice == UpdatePromptChoice.Later)
        {
            return;
        }

        _services.Settings.ShowUpdates();
        if (choice == UpdatePromptChoice.UpdateNow && ApplyCommand.CanExecute(null))
        {
            ApplyCommand.Execute(null);
            return;
        }

        ReviewPending = true;
        ReviewRequested?.Invoke();
    }

    public bool TakeReview()
    {
        bool pending = ReviewPending;
        ReviewPending = false;
        return pending;
    }

    public void Relabel()
    {
        OnPropertyChanged(nameof(Copy));
        OnPropertyChanged(nameof(ApplyLabel));
        Status = _check is null ? string.Empty : S.UpdateStatusText(_check.Status, _check.Latest?.ToString());
        ShowNotes();
    }

    public void Dispose()
    {
        TaskViewModel.Stop(_cancel);
        if (_updater.IsValueCreated)
        {
            _updater.Value.Dispose();
        }
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task CheckAsync() => RunCheckAsync(quiet: false);

    private bool CanApply() => IsIdle && IsAvailable;

    [RelayCommand(CanExecute = nameof(CanApply))]
    private async Task ApplyAsync()
    {
        if (_check is not { } check)
        {
            return;
        }

        Error = string.Empty;
        Result = string.Empty;
        Percent = 0;
        Progress = string.Empty;
        IsDownloading = true;
        using var cancel = new CancellationTokenSource();
        _cancel = cancel;
        try
        {
            VerifiedDownload download = await _updater.Value.DownloadAsync(check, new Sink(this), cancel.Token);
            Progress = S.UpdateVerified(download.Asset.Name);
            _updater.Value.Apply(download, restart: true);
            Application.Current.Exit();
        }
        catch (OperationCanceledException)
        {
            Progress = string.Empty;
            Result = S.UpdateDownloadCancelled;
        }
        catch (Exception ex) when (Describe(ex) is { } text)
        {
            Progress = string.Empty;
            Error = text;
        }
        finally
        {
            _cancel = null;
            IsDownloading = false;
        }
    }

    [RelayCommand(CanExecute = nameof(IsDownloading))]
    private void Cancel() => TaskViewModel.Stop(_cancel);

    [RelayCommand]
    private void OpenPage()
    {
        if (Page is { Length: > 0 } page)
        {
            ShellLauncher.OpenLink(page);
        }
    }

    private async Task RunCheckAsync(bool quiet)
    {
        Error = string.Empty;
        Result = string.Empty;
        Status = S.UpdateChecking;
        IsChecking = true;
        try
        {
            UpdateCheck check = await _updater.Value.CheckAsync(CancellationToken.None);
            _check = check;
            IsAvailable = check.IsAvailable && check.Assets.IsComplete;
            Latest = check.Latest?.ToString() ?? NoVersion;
            Page = check.Page?.AbsoluteUri ?? string.Empty;
            ShowNotes();
            Status = check.Published is { } published
                ? $"{S.UpdateStatusText(check.Status, check.Latest?.ToString())} {S.UpdatePublished(Format.When(published))}"
                : S.UpdateStatusText(check.Status, check.Latest?.ToString());
            if (check.IsAvailable && !IsAvailable)
            {
                Error = S.UpdateIncomplete;
            }

            if (Prompt.Offer(check, automatic: quiet, IsAvailable))
            {
                OfferReady?.Invoke();
            }
        }
        catch (Exception ex) when (Describe(ex) is { } text)
        {
            Status = quiet ? S.UpdateNotChecked : string.Empty;
            Error = (quiet ? null : text) ?? string.Empty;
        }
        finally
        {
            IsChecking = false;
        }
    }

    private void ShowNotes()
    {
        ReleaseLayout layout = ReleaseLayout.Arrange(_bundled, _check);
        LatestCard = layout.Latest is { } latest ? new ReleaseCard(latest, S, latest: true) : ReleaseCard.None;
        History.Clear();
        foreach (ReleaseEntry entry in layout.History)
        {
            History.Add(new ReleaseCard(entry, S));
        }

        ShowLatest = layout.ShowsLatest;
        OnPropertyChanged(nameof(HasNotes));
    }

    public static bool Covers(IReadOnlyList<ReleaseEntry> notes, ReleaseVersion version) => notes.Any(e => e.Is(version));

    private string? Describe(Exception ex) => ex switch
    {
        HttpRequestException { StatusCode: HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests } => S.UpdateRateLimited,
        HttpRequestException http => S.UpdateUnreachable(http.Message),
        TimeoutException => S.UpdateTimedOut,
        UpdateIntegrityException integrity => S.UpdateRejected(integrity.Message),
        JsonException or FormatException => S.UpdateBadAnswer,
        IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception => ex.Message,
        _ => null,
    };

    private void Report(DownloadProgress progress)
    {
        Percent = progress.Percent ?? 0;
        Progress = S.UpdateDownloading(progress.Name, Format.Bytes(progress.Received), progress.Total is { } total ? Format.Bytes(total) : null);
    }

    private sealed class Sink(UpdatesViewModel owner) : IProgress<DownloadProgress>
    {
        public void Report(DownloadProgress value) => owner._services.Post(() => owner.Report(value));
    }
}
