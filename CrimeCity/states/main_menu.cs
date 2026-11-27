using Spear.UI;
using CrimeCity.Ui;
using CrimeCity.Updating;

namespace CrimeCity.States;

public class MainMenu : State
{
    private readonly Stack<UIPanel> _panelStack = new();
    private UIPanel _currentPanel => _panelStack.Peek();
    private readonly IInput _input;
    private readonly StateManager _stateManager;
    private readonly GameUpdater _updater = GameSystems.Provider.GetRequiredService<GameUpdater>();
    private readonly ITts _tts = GameSystems.Provider.GetRequiredService<ITts>();
    private readonly UiContext _ui = GameSystems.Provider.GetRequiredService<UiContext>();

    public MainMenu()
    {
        _input = GameSystems.Provider.GetRequiredService<IInput>();
        _stateManager = GameSystems.Provider.GetRequiredService<StateManager>();
        var game = GameSystems.Provider.GetRequiredService<Game>();

        var mainPanel = new UIPanel(_ui);
        mainPanel.AddWidget(
            new GameMenu<string>(_ui, "Main menu.", ["play", "update", "exit"], announceCount: false, format: Label, onClick: value =>
            {
                if (value is "play")
                    SetupChargen();
                else if (value is "update")
                    _stateManager.AppendState(new UpdateMenu(_updater, onClosed: () => _currentPanel.CurrentWidget?.GainFocus()));
                else if (value is "exit")
                    game.Exit();
            }));
        _panelStack.Push(mainPanel);
    }

    // Read each time the choice is spoken, so the update choice says what the updater is doing right now.
    private string Label(string choice) => choice switch
    {
        "update" => _updater.Phase switch
        {
            UpdatePhase.Downloading => $"update, downloading {_updater.Progress} percent",
            UpdatePhase.Paused => $"update, paused at {_updater.Progress} percent",
            UpdatePhase.Ready => $"update, version {_updater.AvailableVersion} ready",
            UpdatePhase.Available => $"update, version {_updater.AvailableVersion} available",
            _ => "updates",
        },
        _ => choice,
    };

    public override void OnFocus(params object[] args) => ShowRootPanel();

    private void ShowRootPanel()
    {
        var root = _panelStack.ToArray().Last();
        _panelStack.Clear();
        _panelStack.Push(root);
        _currentPanel?.CurrentWidget?.GainFocus();
    }

    public override void OnUnfocus(bool permanently = true)
    {
        if (permanently)
            _panelStack.Clear();
    }


    public bool PreviousPanel()
    {
        if (_panelStack.Count == 1)
            return false;

        _currentPanel?.CurrentWidget?.LoseFocus();
        _panelStack.Pop();
        _currentPanel?.CurrentWidget?.GainFocus();
        return true;
    }


    public void SetupChargen()
    {
        var chargenPanel = new UIPanel(_ui);
        var charNameTextbox = new TextBox(_ui, "Character name");
        chargenPanel.AddWidget(charNameTextbox);
        Button submitButton = new(_ui, "Go forth!");
        submitButton.OnClicked = button => StartGame(charNameTextbox.Value);
        chargenPanel.AddWidget(submitButton);
        _panelStack.Push(chargenPanel);
    }

    public override void OnInput(GameTime gameTime)
    {
        if (_input.KeyPressed(Keys.Escape))
            PreviousPanel();
        _currentPanel.Update(gameTime);
    }


    /// <summary>
    /// Starts a session in a scope of its own, which the game disposes when it ends. Loading the maps happens as the game is built, so a broken map file is caught here, said aloud, and leaves you in the menu to try again.
    /// </summary>
    public void StartGame(string charName)
    {
        if (string.IsNullOrWhiteSpace(charName))
        {
            _tts.Speak("Your character needs a name.");
            return;
        }

        var scope = GameSystems.Provider.CreateScope();
        GamePlayingState game;
        try
        {
            game = new GamePlayingState(scope, charName.Trim());
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            scope.Dispose();
            GameLog.World.Error("Couldn't load the maps", ex);
            _tts.Speak($"Couldn't load the maps. {ex.Message}");
            return;
        }
        _stateManager.SetState(game);
    }
}
