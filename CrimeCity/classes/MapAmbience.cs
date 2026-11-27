using CrimeCity.Shared.Maps;
using Spear.AudioSystem.OpenAl;

namespace CrimeCity.Classes;

/// <summary>Plays a map's sound sources while the map is in play, each one filling its box. Spear's emitters always loop.</summary>
public sealed class MapAmbience(Map map, AudioEngine audio) : IDisposable
{
    // How far from an area's edge its sound starts opening out around you, so stepping in is gradual rather than a switch at the line. To be tuned by ear.
    private const float AreaRadius = 2f;

    private readonly List<Emitter> _emitters = [];

    /// <summary>
    /// A sound source fills its bounds: heard from the nearest point of them, and all around you once you're inside.
    /// The extent is half the box's size, turned into the audio engine's axes like a position, without the sign, since a size has none.
    /// </summary>
    private static PlayOptions AreaOptions(CoordinateRange bounds)
    {
        Vector3 half = bounds.Size / 2f;
        return SoundOptions.At(bounds.Center) with { Extent = new(half.X, half.Z, half.Y), Radius = AreaRadius };
    }

    public void Start()
    {
        foreach (SoundSourceDefinition source in map.SoundSources)
        {
            // A missing or broken file is reported once and that source stays silent, rather than failing the whole map.
            if (!audio.Clips.TryGet(source.AudioPath, out SoundClip? clip))
                continue;
            Emitter emitter = audio.CreateEmitter(source.AudioPath, clip, AreaOptions(source.Bounds));
            emitter.Play();
            _emitters.Add(emitter);
        }
    }

    // The engine outlives the session, so the emitters are taken out of it, not just stopped.
    public void Dispose()
    {
        foreach (Emitter emitter in _emitters)
            audio.Remove(emitter);
        _emitters.Clear();
    }
}
