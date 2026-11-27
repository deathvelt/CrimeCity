using CrimeCity.Classes;
using CrimeCity.Updating;
using Spear.AudioSystem.OpenAl;
using Spear.UI;

namespace CrimeCity.States;

/// <summary>
/// The update screen: a list of what's known, with the status first, read live each time it's spoken, so arrowing onto it while downloading gives the current percentage; then a button for each thing that can be done now, such as pausing, resuming or cancelling, reached with Tab.
/// The download carries on when the screen is closed. When the updater moves to a new phase, the buttons are rebuilt for it and the new status is said once, which is why the updater's own announcements are dropped while the screen is open.
/// </summary>
public sealed class UpdateMenu : State
{
    private enum Line { Status, Downloaded, Speed, Installed, Offered }

    /// <summary>The fewest milliseconds between beeps, so a fast download that moves several percent a frame doesn't buzz.</summary>
    private const long MinimumBeepGapMs = 120;

    private readonly GameUpdater _updater;
    private readonly Action _onClosed;
    private readonly IInput _input = GameSystems.Provider.GetRequiredService<IInput>();
    private readonly ITts _tts = GameSystems.Provider.GetRequiredService<ITts>();
    private readonly StateManager _stateManager = GameSystems.Provider.GetRequiredService<StateManager>();
    private readonly UiContext _ui = GameSystems.Provider.GetRequiredService<UiContext>();
    private readonly AudioEngine _audio = GameSystems.Provider.GetRequiredService<AudioEngine>();
    private readonly UIPanel _panel;
    private UpdatePhase _shownPhase;
    private int _beepedAt = -1;
    private long _lastBeep;

    /// <param name="onClosed">Called after the screen closes, so the menu underneath can say where you are.</param>
    public UpdateMenu(GameUpdater updater, Action onClosed)
    {
        _updater = updater;
        _onClosed = onClosed;
        _panel = new UIPanel(_ui);
    }

    public override void OnFocus(params object[] args) => Build();

    public override void OnInput(GameTime gameTime)
    {
        if (_input.KeyPressed(Keys.Escape))
        {
            Close();
            return;
        }
        _panel.Update(gameTime);
    }

    public override void OnUpdate(GameTime gameTime)
    {
        while (_updater.TryTakeNews(out _))
        {
        }
        if (_updater.Phase != _shownPhase)
            Rebuild();
        BeepProgress();
    }

    /// <summary>
    /// While downloading, a short beep each time the percentage moves, rising from an octave below the tone at the start to an octave above it at the end, the way a screen reader sounds a progress bar. The beep plays only while this screen is open.
    /// </summary>
    private void BeepProgress()
    {
        if (_updater.Phase != UpdatePhase.Downloading)
            return;
        int progress = _updater.Progress;
        if (progress == _beepedAt || Stopwatch.GetElapsedTime(_lastBeep).TotalMilliseconds < MinimumBeepGapMs)
            return;
        _beepedAt = progress;
        _lastBeep = Stopwatch.GetTimestamp();
        // Two to the power of the distance from halfway, in halves: 0.5 at none, 1 at half, 2 when done.
        float pitch = MathF.Pow(2f, (progress - 50) / 50f);
        _audio.Play(Tones.ProgressBeep(_audio), SoundOptions.Plain with { Pitch = pitch });
    }

    // The panel focuses the list on its next update, which speaks the list and its first line, the status.
    private void Build()
    {
        _shownPhase = _updater.Phase;
        // Opening the screen, or a download starting, doesn't beep for the progress already made; the next step does.
        _beepedAt = _updater.Progress;
        _panel.ClearWidgets();
        _panel.AddWidget(new Listbox<Line>(_ui, "Update", LinesFor(_shownPhase), announceCount: false, format: Describe));
        foreach (var (name, action) in ButtonsFor(_shownPhase))
            _panel.AddWidget(new Button(_ui, name) { OnClicked = _ => action() });
        _panel.AddWidget(new Button(_ui, "Back") { OnClicked = _ => Close() });
    }

    /// <summary>
    /// Rebuilds for a new phase, keeping focus where it was. On the list, the panel refocuses it and it announces the new status itself. On a button, the status is said and focus returns to the button in the same place, which for Pause is Resume and the other way round; there being fewer buttons now, it moves to the last.
    /// </summary>
    private void Rebuild()
    {
        int focused = FocusedIndex();
        Build();
        if (focused <= 0)
            return;
        _tts.Speak(StatusText());
        _panel.MoveWidgetCursor(Math.Min(focused, _panel.Widgets.Count - 1), exactly: true);
    }

    private int FocusedIndex()
    {
        for (int i = 0; i < _panel.Widgets.Count; i++)
        {
            if (ReferenceEquals(_panel.Widgets[i], _panel.CurrentWidget))
                return i;
        }
        return -1;
    }

    // While downloading, how much is done and how fast; while paused, how much is done. Each line is read live, like the status.
    private Line[] LinesFor(UpdatePhase phase) => phase switch
    {
        UpdatePhase.NotInstalled => [Line.Status],
        UpdatePhase.Downloading => [Line.Status, Line.Downloaded, Line.Speed, Line.Installed, Line.Offered],
        UpdatePhase.Paused => [Line.Status, Line.Downloaded, Line.Installed, Line.Offered],
        _ when _updater.AvailableVersion is not null => [Line.Status, Line.Installed, Line.Offered],
        _ => [Line.Status, Line.Installed],
    };

    private string Describe(Line line) => line switch
    {
        Line.Status => StatusText(),
        Line.Downloaded => $"{Size(_updater.Meter.ReceivedBytes)} of {Size(_updater.Meter.TotalBytes)} downloaded, {Size(_updater.Meter.RemainingBytes)} left.",
        Line.Speed => SpeedText(),
        Line.Installed => $"Installed version {_updater.CurrentVersion}",
        _ => $"New version {_updater.AvailableVersion}",
    };

    private string SpeedText() => _updater.Meter.BytesPerSecond switch
    {
        null => "Measuring the speed.",
        < 1 => "No data arriving.",
        double speed when _updater.Meter.TimeLeft is TimeSpan left => $"{Size((long)speed)} a second, about {Duration(left)} left.",
        double speed => $"{Size((long)speed)} a second.",
    };

    // Sizes and times in words, since a screen reader spells out abbreviations such as MB letter by letter.
    private static string Size(long bytes) => bytes switch
    {
        < 1024 * 1024 => Count((int)Math.Max(1, Math.Round(bytes / 1024.0)), "kilobyte"),
        _ => $"{bytes / (1024.0 * 1024.0):0.0} megabytes",
    };

    private static string Duration(TimeSpan time) => time.TotalSeconds switch
    {
        < 60 => Count(Math.Max(1, (int)Math.Round(time.TotalSeconds)), "second"),
        < 3600 => $"{Count((int)time.TotalMinutes, "minute")} {Count(time.Seconds, "second")}",
        _ => $"{Count((int)time.TotalHours, "hour")} {Count(time.Minutes, "minute")}",
    };

    private static string Count(int count, string unit) => count == 1 ? $"1 {unit}" : $"{count} {unit}s";

    private string StatusText() => _updater.Phase switch
    {
        UpdatePhase.NotInstalled => "This copy can't update itself. Updates come to copies installed or unzipped from a release.",
        UpdatePhase.Idle => "Not checked for updates yet.",
        UpdatePhase.Checking => "Checking for updates.",
        UpdatePhase.UpToDate => "Up to date.",
        UpdatePhase.Available => $"Version {_updater.AvailableVersion} is available.",
        UpdatePhase.Downloading => $"Downloading, {_updater.Progress} percent.",
        UpdatePhase.Paused => $"Paused at {_updater.Progress} percent.",
        UpdatePhase.Ready => $"Version {_updater.AvailableVersion} is downloaded and ready to install.",
        _ => _updater.Failure ?? "The update failed.",
    };

    /// <summary>The buttons for what can be done in this phase, before Back, which every phase has.</summary>
    private (string Name, Action Action)[] ButtonsFor(UpdatePhase phase) => phase switch
    {
        UpdatePhase.Idle or UpdatePhase.UpToDate => [("Check for updates", () => _updater.CheckForUpdates())],
        UpdatePhase.Available => [("Download", _updater.StartDownload)],
        UpdatePhase.Downloading => [("Pause", _updater.Pause), ("Cancel download", _updater.Cancel)],
        UpdatePhase.Paused => [("Resume", _updater.StartDownload), ("Cancel download", _updater.Cancel)],
        UpdatePhase.Ready => [("Restart and update now", _updater.RestartToUpdate)],
        // A failed check offers another check; a failed download offers to carry on from where it stopped.
        UpdatePhase.Failed when _updater.AvailableVersion is null => [("Check for updates", () => _updater.CheckForUpdates())],
        UpdatePhase.Failed => [("Retry download", _updater.StartDownload), ("Cancel download", _updater.Cancel)],
        _ => [],
    };

    private void Close()
    {
        _stateManager.RootState?.Pop();
        _onClosed();
    }
}
