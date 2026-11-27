using CrimeCity.Classes;

namespace CrimeCity.States;

// Test and diagnostic commands, kept apart from gameplay so they can be deleted with this file and never ship: a release build leaves AddDebugBindings unimplemented, and the compiler then removes the call along with it.
public sealed partial class GamePlayingState
{
    partial void AddDebugBindings(InputBindings bindings);

#if DEBUG
    partial void AddDebugBindings(InputBindings bindings)
    {
        bindings.Add(Keys.L, DumpEntities, 0);
        bindings.Add(Keys.F2, () => _tts.Speak($"{_character.GetComponent<RigidBody>()?.Velocity}"));
        bindings.Add(Keys.F7, () => _audio.Play("UI/error.ogg", SoundOptions.Plain));
        // Ten metres east of where you stand, at your feet, to check that east sounds to the right.
        bindings.Add(Keys.V, () => _audio.Play("footsteps/concrete/run1.ogg", SoundOptions.At(_character.Transform.Position + new Vector3(10f, 0f, 0f))));
    }

    // Speaks every physics entity's position, velocity and bounds.
    private void DumpEntities()
    {
        _audio.Play("UI/click.ogg", SoundOptions.Plain);
        _tts.Speak("All entities:");
        foreach (var entity in _physicsSystem.Entities)
        {
            if (entity.GetComponent<RigidBody>() is RigidBody rb && entity.GetComponent<ICollider>() is not null)
                _tts.Speak($"{entity.ID} at {entity.Transform.Position}, {rb.Velocity}. Bounds: min {entity.Bounds.Min}, max {entity.Bounds.Max}");
        }
    }
#endif
}
