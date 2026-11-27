using CrimeCity.Classes;
using CrimeCity.Shared;
using CrimeCity.Shared.Classes;
using CrimeCity.Shared.Maps;
using Spear.AudioSystem.OpenAl;

namespace CrimeCity.Components;

/// <summary>Footsteps while a character walks or runs on the ground, and a landing when it comes down hard enough to hear.</summary>
public sealed class MovementEffectsComponent(AudioEngine audio, PhysicsSystem physics) : IComponent
{
    private const float MetersPerFootstep = 1.0f;

    /// <summary>The slowest fall, in metres per second, that makes a landing sound: about what a drop of 15 centimetres reaches, so dropping off any block is heard.</summary>
    private const float LandingSpeed = 1.7f;

    // Your own steps are fixed to your head: below it, where your feet are, and a little ahead, since a sound straight under the ears can only be heard dead centre.
    private static readonly Vector3 OwnFeet = new(0f, -1.6f, -0.3f);

    private static readonly string[] RunPatterns = BuildPatterns("run");
    private static readonly string[] WalkPatterns = BuildPatterns("walk");
    private static readonly string[] LandPatterns = BuildPatterns("land");

    private BaseGameEntity _entity = default!;
    private Transform _transform = default!;
    private RigidBody _rigidBody = default!;
    private CharacterMovementStateComponent _movementState = default!;
    private bool _positional;
    private float _accumulator;

    private static string[] BuildPatterns(string verb) =>
        Enum.GetNames<TerrainType>().Select(name => $"footsteps/{name.ToLowerInvariant()}/{verb}*").ToArray();

    public override void Initialize(BaseGameEntity entity)
    {
        _entity = entity;
        _transform = entity.Transform;
        _rigidBody = entity.GetComponent<RigidBody>() ?? throw new InvalidOperationException($"Entity {entity.ID} has no rigid body.");
        _movementState = entity.GetComponent<IMovementStateComponent>() as CharacterMovementStateComponent
            ?? throw new InvalidOperationException($"Entity {entity.ID} has no movement state.");
        _positional = entity is not Entity { IsListener: true };
        entity.EventBus.Subscribe<EvtOnGrounded>(OnLanded);
    }

    public override void Update(float deltaTime)
    {
        if (!_rigidBody.IsGrounded)
            return;
        float speed = new Vector2(_rigidBody.Velocity.X, _rigidBody.Velocity.Y).Length();
        if (speed <= 0.05f)
            return;

        if (_movementState.IsMoving)
            _accumulator += speed * deltaTime;
        if (_accumulator < MetersPerFootstep)
            return;

        string[] patterns = _movementState.IsRunning ? RunPatterns : WalkPatterns;
        string[] fallback = _movementState.IsRunning ? WalkPatterns : RunPatterns;
        int terrain = (int)physics.GroundUnder(_entity);
        if (audio.Clips.TryGetSet(patterns[terrain], out var steps) || audio.Clips.TryGetSet(fallback[terrain], out steps))
            audio.Play(steps.Next(), Where());
        _accumulator %= MetersPerFootstep;
    }

    private void OnLanded(EvtOnGrounded landing)
    {
        if (landing.Velocity > -LandingSpeed)
            return;
        // The step count starts over, so the first step after landing comes a full stride later instead of on top of the landing.
        _accumulator = 0f;
        audio.PlayRandom(LandPatterns[(int)landing.LandedOn], Where());
    }

    // Other people's steps are where their feet are; your own are fixed to your head.
    private PlayOptions Where() => _positional
        ? SoundOptions.At(_transform.Position)
        : new PlayOptions { Relative = true, Position = OwnFeet };
}
