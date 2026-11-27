using Spear.AudioSystem.OpenAl;

namespace CrimeCity.Classes;

/// <summary>The play options most of the game's sounds share, and the one place the world's axes are turned into the audio engine's.</summary>
public static class SoundOptions
{
    /// <summary>
    /// A world position as the audio engine takes it. The world has X east, Y north and Z up; OpenAL has x to the right, y up and negative z ahead.
    /// With the listener facing north, east is to the right, up is up and north is ahead, so X stays, Z becomes y, and Y becomes negative z.
    /// </summary>
    public static Vector3 ToAudio(Vector3 world) => new(world.X, world.Z, -world.Y);

    /// <summary>Played as recorded, not in the world: interface sounds, and the player's own sounds that come from no particular place.</summary>
    public static PlayOptions Plain => new() { Spatial = false };

    /// <summary>At a point in the world, optionally fading to silence by <paramref name="reach"/> metres. No point plays it plainly.</summary>
    public static PlayOptions At(Vector3? position, float? reach = null)
    {
        if (position is not { } point)
            return Plain;
        PlayOptions options = new() { Position = ToAudio(point) };
        return reach is { } distance ? options with { MaxDistance = distance } : options;
    }
}
