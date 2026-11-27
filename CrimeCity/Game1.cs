using Spear.AudioSystem.OpenAl;
using CrimeCity.States;
using CrimeCity.Updating;

namespace CrimeCity;

public class TheGame : Game
{
    private readonly GraphicsDeviceManager _graphics;
    private AudioEngine _audio = default!;
    private IInput _input = default!;
    private ITts _tts = default!;
    private GameUpdater _updater = default!;

    public StateManager StateManagerInstance = default!;
    public TheGame()
    {
        _graphics = new GraphicsDeviceManager(this);
        Content.RootDirectory = "Content";
        IsMouseVisible = true;
    }

    protected override void Initialize()
    {
        base.Initialize();
        var services = new ServiceCollection();
        services.AddSingleton<Game>(this);
        GameSystems.AddGenericEngineTemplate(services);
        GameTemplate.AddGameTemplate(services);
        // Every sound plays through OpenAL Soft. Spear's own template still registers its SoLoud system, but nothing asks for it, so it's never started. The sounds are copied beside the game, so an installed copy started from a shortcut finds them as well as one run from the project.
        services.AddSingleton(_ => new AudioEngine(Path.Combine(AppContext.BaseDirectory, "sounds"), new AudioSettings()));
        services.AddSingleton<GameUpdater>();
        GameSystems.Initialize(services.BuildServiceProvider());

        _input = GameSystems.Provider.GetRequiredService<IInput>();
        _tts = GameSystems.Provider.GetRequiredService<ITts>();
        _audio = GameSystems.Provider.GetRequiredService<AudioEngine>();
        // Left to choose, OpenAL Soft takes the first head it finds, which with measured heads installed can be a real person's, uneven enough to pull a sound right below you to one side. The KU100 is a dummy head built to be symmetric; with none installed, OpenAL Soft's own head is used, which is symmetric too.
        _audio.Apply(_audio.Settings with { HrtfName = _audio.FindHrtf("KU100 full 2deg", "SADIE D1 KU100") });
        StateManagerInstance = GameSystems.Provider.GetRequiredService<StateManager>();

        Thread.Sleep(150);
        StateManagerInstance.SetState(new MainMenu());
        _updater = GameSystems.Provider.GetRequiredService<GameUpdater>();
        _updater.CheckForUpdates(quietIfNone: true);
    }


    protected override void Update(GameTime gameTime)
    {
        base.Update(gameTime);
        _input.Update(gameTime);
        StateManagerInstance.Update(gameTime);
        // The updater works in the background and queues what it has to say; it's spoken here, on the game thread, wherever the player is.
        while (_updater.TryTakeNews(out string news))
            _tts.Speak(news);
        _audio.Update((float)gameTime.ElapsedGameTime.TotalSeconds);
    }

    protected override void UnloadContent()
    {
        StateManagerInstance?.RootState?.OnUnfocus(permanently: true);
        _updater?.InstallOnExit();
        // The container owns the app-wide services, such as the audio engine, and disposes them here.
        (GameSystems.Provider as IDisposable)?.Dispose();
    }
}
