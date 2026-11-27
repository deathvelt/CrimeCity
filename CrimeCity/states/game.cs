using CrimeCity.Classes;
using CrimeCity.Shared.Maps;
using CrimeCity.World;
using Spear.AudioSystem.OpenAl;

namespace CrimeCity.States;

public sealed partial class GamePlayingState : State, IDisposable
{
    /// <summary>The map a new game starts on, by the name its file gives it.</summary>
    public const string StartingMap = "main";

    private const float FixedDt = FixedStep.Seconds;

    private static readonly string[] CompassPoints = ["north", "northeast", "east", "southeast", "south", "southwest", "west", "northwest"];

    private bool _disposed;
    private readonly IServiceScope _sessionScope;
    private readonly StateManager _stateManager;
    private readonly Player _character;
    private readonly PhysicsSystem _physicsSystem;
    private readonly AudioEngine _audio;
    private readonly ITts _tts;
    private readonly GameEntityManager _entityManager;
    private readonly MapAmbience _ambience;
    private float _accumulator;

    /// <exception cref="IOException">The map folder or a file in it can't be read.</exception>
    /// <exception cref="InvalidDataException">A map file doesn't parse.</exception>
    public GamePlayingState(IServiceScope scope, string characterName)
    {
        _sessionScope = scope;
        IServiceProvider services = scope.ServiceProvider;
        _audio = services.GetRequiredService<AudioEngine>();
        _tts = services.GetRequiredService<ITts>();
        _stateManager = services.GetRequiredService<StateManager>();
        _physicsSystem = services.GetRequiredService<PhysicsSystem>();
        _entityManager = services.GetRequiredService<GameEntityManager>();

        services.GetRequiredService<MapLoader>().LoadAll(Path.Combine(AppContext.BaseDirectory, MapLoader.DefaultDirectory));
        Map map = services.GetRequiredService<MapManager>().Resolve(StartingMap);
        _character = _entityManager.SpawnPlayer(characterName, map);
        _ambience = new MapAmbience(map, _audio);
    }

    public override void OnFocus(params object[] args)
    {
        SetupInput();
        _ambience.Start();
        _tts.Speak($"Welcome to CrimeCity, {_character.Name}!");
    }


    public void SetupInput()
    {
        _stateInputBindings = new InputBindings {
            { Keys.Escape, CleanupState },
            { Keys.H, () => _tts.Speak($"{_character.Health} health.") },
            { Keys.C, SpeakPosition },
            { Keys.B, OpenBuilderMenu },
            { Keys.OemOpenBrackets, () => _character.Buffers.NavigateBuffers(-1), 100 },
            { Keys.OemCloseBrackets, () => _character.Buffers.NavigateBuffers(1), 100 },
            { Keys.OemComma, () => _character.Buffers.NavigateBufferMessages(-1), 60 },
            { Keys.OemPeriod, () => _character.Buffers.NavigateBufferMessages(1), 60 },
        };
        AddDebugBindings(_stateInputBindings);
    }

    public override void OnInput(GameTime gameTime)
    {
        float deltaTime = (float)gameTime.ElapsedGameTime.TotalSeconds;
        _stateInput.ProcessBindings(_stateInputBindings!, gameTime);
        _character.Controller?.Update(deltaTime);
    }

    public override void OnUpdate(GameTime gameTime)
    {
        float frameTime = (float)gameTime.ElapsedGameTime.TotalSeconds;
        _accumulator += frameTime;

        // The simulation advances in fixed steps, however long the frame was, so movement and falling come out the same at any frame rate. Each step reads the controller once, so a menu open over the game blocks movement for exactly the steps it's open.
        while (_accumulator >= FixedDt)
        {
            _accumulator -= FixedDt;
            if (_character.Controller is { } controller)
            {
                InputState input = controller.Sample(blocked: ChildStates.Count > 0);
                CharacterMovement.Apply(input, _character.GetComponent<RigidBody>()!, _character.MovementState, _character.WalkSpeed, _character.RunSpeed);
            }
            _physicsSystem.Step(FixedDt);
        }

        // Presentation runs once a frame, after however many steps the frame took: the listener follows the player and footsteps advance by the frame's elapsed time.
        _entityManager.Update(frameTime);
    }

    // Where you are in metres, and the way you last moved.
    private void SpeakPosition()
    {
        Vector3 position = _character.Transform.Position;
        _tts.Speak($"{position.X:f1}, {position.Y:f1}, {position.Z:f1}, facing {Compass(_character.MovementState.Facing)}");
    }

    /// <summary>The nearest of the eight compass points to a direction across the ground, X east and Y north.</summary>
    public static string Compass(Vector2 facing)
    {
        // Measured clockwise from north, as a compass is, so north is 0 and east a quarter turn.
        float angle = MathF.Atan2(facing.X, facing.Y);
        int sector = (int)MathF.Round(angle / (MathF.PI / 4f));
        return CompassPoints[(sector % 8 + 8) % 8];
    }

    public void OpenBuilderMenu() => _stateManager.AppendState(new BuilderMenu(_character.Map) { IsTransparent = true });


    public void CleanupState()
    {
        Dispose();
        _stateManager.SetState(new MainMenu());
    }


    public override void OnUnfocus(bool permanently = true)
    {
        if (permanently)
            Dispose();
    }


    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        GameLog.Session.Info("Left the game.");
        _ambience.Dispose();
        // The audio engine is app-wide and the next session reuses it, so only this session's sounds are stopped.
        _audio.StopAll();
        _sessionScope.Dispose();
    }
}
