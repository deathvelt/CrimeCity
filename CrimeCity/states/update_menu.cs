using CrimeCity.Classes;
using CrimeCity.Ui;
using CrimeCity.Updating;
using Spear.AudioSystem.OpenAl;
using Spear.UI;

namespace CrimeCity.States;

/// <summary>
/// The update screen: a list whose first item is the status, read live each time it's spoken, so arrowing onto it while downloading gives the current percentage, followed by what can be done now, such as pausing, resuming or cancelling.
/// The download carries on when the screen is closed. When the updater moves to a new phase, the list is rebuilt with that phase's choices and announces the new status, which is why the updater's own announcements are dropped while it's open.
/// </summary>
public sealed class UpdateMenu : State
{
    private enum Item { Status, Check, Download, Pause, Resume, Cancel, Retry, Restart, Back }

    /// <summary>A soft 440 Hz sine of 70 milliseconds, made with ffmpeg; docs/notes.md has the command. It's played at a pitch set by the progress rather than stored at every pitch.</summary>
    private const string ProgressBeep = "UI/progress.ogg";

    /// <summary>The fewest milliseconds between beeps, so a fast download that moves several percent a frame doesn't buzz.</summary>
    private const long MinimumBeepGapMs = 120;

    private readonly GameUpdater _updater;
    private readonly Action _onClosed;
    private readonly IInput _input = GameSystems.Provider.GetRequiredService<IInput>();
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
            Build();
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
        _audio.Play(ProgressBeep, SoundOptions.Plain with { Pitch = pitch });
    }

    // The panel focuses the new list on its next update, which speaks the list and its first item, the status.
    private void Build()
    {
        _shownPhase = _updater.Phase;
        // Opening the screen, or a download starting, doesn't beep for the progress already made; the next step does.
        _beepedAt = _updater.Progress;
        _panel.ClearWidgets();
        _panel.AddWidget(new GameMenu<Item>(_ui, "Update", ItemsFor(_shownPhase), Choose, announceCount: false, format: Describe));
    }

    private Item[] ItemsFor(UpdatePhase phase) => phase switch
    {
        UpdatePhase.Idle or UpdatePhase.UpToDate => [Item.Status, Item.Check, Item.Back],
        UpdatePhase.Available => [Item.Status, Item.Download, Item.Back],
        UpdatePhase.Downloading => [Item.Status, Item.Pause, Item.Cancel, Item.Back],
        UpdatePhase.Paused => [Item.Status, Item.Resume, Item.Cancel, Item.Back],
        UpdatePhase.Ready => [Item.Status, Item.Restart, Item.Back],
        // A failed check offers another check; a failed download offers to carry on from where it stopped.
        UpdatePhase.Failed when _updater.AvailableVersion is null => [Item.Status, Item.Check, Item.Back],
        UpdatePhase.Failed => [Item.Status, Item.Retry, Item.Cancel, Item.Back],
        _ => [Item.Status, Item.Back],
    };

    private string Describe(Item item) => item switch
    {
        Item.Status => StatusText(),
        Item.Check => "Check for updates",
        Item.Download => "Download",
        Item.Pause => "Pause",
        Item.Resume => "Resume",
        Item.Cancel => "Cancel download",
        Item.Retry => "Retry download",
        Item.Restart => "Restart and update now",
        _ => "Back",
    };

    private string StatusText()
    {
        string current = _updater.CurrentVersion, next = _updater.AvailableVersion ?? "";
        return _updater.Phase switch
        {
            UpdatePhase.NotInstalled => "This copy can't update itself. Updates come to copies installed from a release.",
            UpdatePhase.Idle => $"You have version {current}.",
            UpdatePhase.Checking => "Checking for updates.",
            UpdatePhase.UpToDate => $"Up to date, at version {current}.",
            UpdatePhase.Available => $"Version {next} is available. You have {current}.",
            UpdatePhase.Downloading => $"Downloading version {next}, {_updater.Progress} percent.",
            UpdatePhase.Paused => $"Download of version {next} paused at {_updater.Progress} percent.",
            UpdatePhase.Ready => $"Version {next} is downloaded and ready.",
            _ => _updater.Failure ?? "The update failed.",
        };
    }

    private void Choose(Item item)
    {
        switch (item)
        {
            case Item.Check:
                _updater.CheckForUpdates();
                break;
            case Item.Download or Item.Resume or Item.Retry:
                _updater.StartDownload();
                break;
            case Item.Pause:
                _updater.Pause();
                break;
            case Item.Cancel:
                _updater.Cancel();
                break;
            case Item.Restart:
                _updater.RestartToUpdate();
                break;
            case Item.Back:
                Close();
                break;
        }
    }

    private void Close()
    {
        _stateManager.RootState?.Pop();
        _onClosed();
    }
}
