using System.Collections.Concurrent;
using Velopack;
using Velopack.Locators;
using Velopack.Sources;

namespace CrimeCity.Updating;

public enum UpdatePhase
{
    /// <summary>Neither installed nor unzipped from a release, such as a build run from the project, so there's nothing to update.</summary>
    NotInstalled,
    /// <summary>Installed, and no check has run yet.</summary>
    Idle,
    Checking,
    UpToDate,
    /// <summary>A newer version exists and isn't downloading, because the download was cancelled.</summary>
    Available,
    Downloading,
    Paused,
    /// <summary>Downloaded and verified. It installs on restart, or when the game is quit.</summary>
    Ready,
    /// <summary>The check or the download failed; <see cref="GameUpdater.Failure"/> says why.</summary>
    Failed,
}

/// <summary>
/// Checks GitHub for a newer release and downloads it in the background, while the game goes on. Pausing keeps what's been fetched and resuming carries on from there; cancelling throws it away.
/// The work runs on the thread pool, so everything the game reads is a single value written last, and anything to say is queued for the game thread through <see cref="TryTakeNews"/>, since speech belongs there.
/// </summary>
public sealed class GameUpdater
{
    /// <summary>The repository whose releases are the game's updates. The release script publishes to the same place.</summary>
    public const string RepoUrl = "https://github.com/deathvelt/CrimeCity";

    /// <summary>A paused download older than this was overtaken by a newer release long ago, so its partial files are deleted at start-up.</summary>
    private static readonly TimeSpan StalePartialAge = TimeSpan.FromDays(14);

    private readonly UpdateManager? _manager;
    private readonly ResumableDownloader? _downloader;
    private readonly ConcurrentQueue<string> _news = new();
    private readonly Lock _gate = new();

    private volatile UpdatePhase _phase;
    private volatile int _progress;
    private volatile string? _failure;
    private UpdateInfo? _update;
    private VelopackAsset? _ready;
    private CancellationTokenSource? _download;
    private bool _discardOnStop;

    /// <summary>
    /// Velopack's own choice in DownloadUpdatesAsync, repeated so the size is known before the first byte: the deltas when there's a local package to apply them to, at most ten of them, adding up to no more than the full package; otherwise the full package.
    /// </summary>
    private const int MaximumDeltasBeforeFallback = 10;

    /// <summary>The game's updater, reading this repository's GitHub releases.</summary>
    public GameUpdater() : this(ForInstalledCopy())
    {
    }

    /// <summary>An updater over any update manager, so a test can give it a local source and a locator that pretends the game is installed.</summary>
    internal GameUpdater(UpdateManager manager, ResumableDownloader downloader) : this((manager, downloader))
    {
    }

    private GameUpdater((UpdateManager Manager, ResumableDownloader Downloader)? parts)
    {
        if (parts is not { } found || !found.Manager.IsInstalled)
        {
            _phase = UpdatePhase.NotInstalled;
            return;
        }
        _manager = found.Manager;
        _downloader = found.Downloader;
        _downloader.BytesProgress = Meter.Report;
        _downloader.DiscardPartialsOlderThan(StalePartialAge);
        _phase = UpdatePhase.Idle;
    }

    // VelopackApp.Run in Main sets the locator, and an installed copy has a root folder above its own, which holds the partial downloads so they survive updates. Without either, this copy can't update.
    private static (UpdateManager, ResumableDownloader)? ForInstalledCopy()
    {
        if (!VelopackLocator.IsCurrentSet || VelopackLocator.Current.RootAppDir is not string root)
            return null;
        var downloader = new ResumableDownloader(Path.Combine(root, "partial-downloads"));
        return (new UpdateManager(new GithubSource(RepoUrl, accessToken: null, prerelease: false, downloader)), downloader);
    }

    public UpdatePhase Phase => _phase;

    /// <summary>The download's progress from 0 to 100, meaningful while downloading or paused.</summary>
    public int Progress => _progress;

    /// <summary>How much of the download is done, how much is left and how fast it's going. Meaningful while downloading or paused.</summary>
    public DownloadMeter Meter { get; } = new();

    /// <summary>Why the last check or download failed, said in plain words.</summary>
    public string? Failure => _failure;

    public string CurrentVersion => _manager?.CurrentVersion?.ToString() ?? "a development build";

    /// <summary>The version being offered: the one downloaded and ready, or the one a check found.</summary>
    public string? AvailableVersion => (Volatile.Read(ref _ready)?.Version ?? Volatile.Read(ref _update)?.TargetFullRelease.Version)?.ToString();

    /// <summary>Takes the next thing the updater wants said, if any. Call it from the game thread.</summary>
    public bool TryTakeNews(out string message) => _news.TryDequeue(out message!);

    /// <summary>
    /// Looks for a newer version and, finding one, starts downloading it straight away, so friends get updates without having to ask.
    /// At start-up the game passes <paramref name="quietIfNone"/> so that being up to date, or offline, isn't announced every launch; a check the player asks for says either way.
    /// </summary>
    public void CheckForUpdates(bool quietIfNone = false)
    {
        lock (_gate)
        {
            if (_manager is null || _phase is UpdatePhase.Checking or UpdatePhase.Downloading or UpdatePhase.Paused or UpdatePhase.Ready)
                return;
            _failure = null;
            _phase = UpdatePhase.Checking;
        }
        _ = Task.Run(() => CheckAsync(quietIfNone));
    }

    private async Task CheckAsync(bool quietIfNone)
    {
        try
        {
            // A download finished in an earlier session that hasn't been installed yet is ready as it is.
            if (_manager!.UpdatePendingRestart is VelopackAsset pending)
            {
                MarkReady(pending);
                return;
            }

            UpdateInfo? update = await _manager.CheckForUpdatesAsync().ConfigureAwait(false);
            if (update is null)
            {
                _phase = UpdatePhase.UpToDate;
                if (!quietIfNone)
                    _news.Enqueue($"CrimeCity is up to date, at version {CurrentVersion}.");
                return;
            }

            Volatile.Write(ref _update, update);
            _news.Enqueue($"Version {update.TargetFullRelease.Version} is available. Downloading it now.");
            lock (_gate)
                _phase = UpdatePhase.Available;
            StartDownload();
        }
        catch (Exception ex)
        {
            GameLog.Session.Warn("The update check failed", ex);
            Fail($"Couldn't check for updates. {Describe(ex)}", announce: !quietIfNone);
        }
    }

    /// <summary>Starts the download, or resumes a paused or failed one from what's already on disk.</summary>
    public void StartDownload()
    {
        CancellationTokenSource download;
        UpdateInfo update;
        lock (_gate)
        {
            if (_manager is null || _update is null || _phase is not (UpdatePhase.Available or UpdatePhase.Paused or UpdatePhase.Failed))
                return;
            update = _update;
            _failure = null;
            _download = download = new CancellationTokenSource();
            _discardOnStop = false;
            _phase = UpdatePhase.Downloading;
            Meter.Start(PlannedBytes(update));
        }
        _ = Task.Run(() => DownloadAsync(update, download));
    }

    private static long PlannedBytes(UpdateInfo update)
    {
        long deltas = update.DeltasToTarget.Sum(delta => delta.Size);
        int count = update.DeltasToTarget.Length;
        bool useDeltas = update.BaseRelease?.FileName is not null && count is > 0 and <= MaximumDeltasBeforeFallback && deltas <= update.TargetFullRelease.Size;
        return useDeltas ? deltas : update.TargetFullRelease.Size;
    }

    private async Task DownloadAsync(UpdateInfo update, CancellationTokenSource download)
    {
        try
        {
            await _manager!.DownloadUpdatesAsync(update, percent => _progress = percent, download.Token).ConfigureAwait(false);
            MarkReady(update.TargetFullRelease);
        }
        catch (OperationCanceledException) when (download.IsCancellationRequested)
        {
            lock (_gate)
            {
                if (_discardOnStop)
                {
                    _downloader!.DiscardPartials();
                    _progress = 0;
                    _phase = UpdatePhase.Available;
                    _news.Enqueue("Download cancelled.");
                }
                else
                {
                    _phase = UpdatePhase.Paused;
                    _news.Enqueue($"Paused at {_progress} percent.");
                }
            }
        }
        catch (Exception ex)
        {
            // Partial files stay, so retrying resumes rather than starting over.
            GameLog.Session.Warn("The update download failed", ex);
            Fail($"The download stopped. {Describe(ex)}", announce: true);
        }
        finally
        {
            lock (_gate)
            {
                if (_download == download)
                    _download = null;
            }
            download.Dispose();
        }
    }

    /// <summary>Stops the download, keeping what's been fetched for <see cref="StartDownload"/> to resume.</summary>
    public void Pause() => Stop(discard: false);

    /// <summary>Stops the download and throws away what's been fetched. A paused download is thrown away at once.</summary>
    public void Cancel()
    {
        lock (_gate)
        {
            if (_phase is UpdatePhase.Paused or UpdatePhase.Failed && _update is not null)
            {
                _downloader!.DiscardPartials();
                _progress = 0;
                _phase = UpdatePhase.Available;
                _news.Enqueue("Download cancelled.");
                return;
            }
        }
        Stop(discard: true);
    }

    // The download notices the cancellation and finishes on its own thread, which is where the phase changes, so a resume can't start while the old download is still unwinding.
    private void Stop(bool discard)
    {
        lock (_gate)
        {
            if (_phase != UpdatePhase.Downloading || _download is null)
                return;
            _discardOnStop = discard;
            _download.Cancel();
        }
    }

    /// <summary>Installs the downloaded version and starts it. The game exits here.</summary>
    public void RestartToUpdate()
    {
        if (_manager is not null && _ready is not null && _phase == UpdatePhase.Ready)
            _manager.ApplyUpdatesAndRestart(_ready);
    }

    /// <summary>Called as the game closes: a downloaded version installs once it has exited, so the next launch is already up to date.</summary>
    public void InstallOnExit()
    {
        if (_manager is not null && _ready is not null && _phase == UpdatePhase.Ready)
            _manager.WaitExitThenApplyUpdates(_ready, silent: true, restart: false);
    }

    private void MarkReady(VelopackAsset asset)
    {
        lock (_gate)
        {
            _ready = asset;
            _progress = 100;
            _phase = UpdatePhase.Ready;
        }
        _news.Enqueue($"Version {asset.Version} is downloaded. Restart from the update menu to play it now, or it installs when you quit.");
    }

    private void Fail(string message, bool announce)
    {
        lock (_gate)
        {
            _failure = message;
            _phase = UpdatePhase.Failed;
        }
        if (announce)
            _news.Enqueue(message);
    }

    // What went wrong, in words a player can act on. The full exception goes to the log.
    private static string Describe(Exception ex) => ex switch
    {
        HttpRequestException { StatusCode: null } => "The internet connection seems to be down.",
        HttpRequestException { StatusCode: System.Net.HttpStatusCode.Forbidden } => "GitHub is limiting requests for now; try again in an hour.",
        HttpRequestException http => $"The server answered {(int)http.StatusCode!}.",
        IOException io when (io.HResult & 0xFFFF) is 0x70 or 0x27 => "The disk is full.",
        IOException => "A file couldn't be read or written.",
        UnauthorizedAccessException => "A file couldn't be written.",
        _ => "Something went wrong; the log has the details.",
    };
}
