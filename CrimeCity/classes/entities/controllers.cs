namespace CrimeCity.Controllers;

public interface IController
{
    bool IsRunning { get; }

    /// <summary>The input for one simulation step. Blocked, it's empty, as when a menu is open over the game.</summary>
    InputState Sample(bool blocked = false);
    void Update(float deltaTime);
}

public sealed class PlayerController(IInput input) : IController
{
    private static readonly (Keys Key, InputButtons Button)[] Arrows =
    [
        (Keys.Left, InputButtons.Left),
        (Keys.Right, InputButtons.Right),
        (Keys.Down, InputButtons.Back),
        (Keys.Up, InputButtons.Front),
    ];

    // Arrows pressed since the last sample. Input is read once a frame but sampled once per physics step, so a tap that's released before the next step still counts for that step instead of being lost.
    private InputButtons _tapped;

    public bool IsRunning => input.CtrlDown;

    public void Update(float deltaTime)
    {
        foreach (var (key, button) in Arrows)
        {
            if (input.KeyPressed(key))
                _tapped |= button;
        }
    }

    public InputState Sample(bool blocked = false)
    {
        InputButtons buttons = _tapped;
        _tapped = InputButtons.None;
        if (blocked)
            return default;

        foreach (var (key, button) in Arrows)
        {
            if (input.KeyDown(key))
                buttons |= button;
        }
        if (IsRunning)
            buttons |= InputButtons.Run;
        return new InputState(buttons);
    }
}
