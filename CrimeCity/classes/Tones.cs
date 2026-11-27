using Spear.AudioSystem.OpenAl;

namespace CrimeCity.Classes;

/// <summary>Sounds synthesized in code rather than recorded, each rendered once into a clip the first time it's wanted and played like any other.</summary>
public static class Tones
{
    private const int SampleRate = 44100;

    // Kept here once made, since the clip library refuses a second clip under the same name. The audio engine lives as long as the game, so the clip does too. Game thread only, like the engine.
    private static SoundClip? s_progressBeep;

    /// <summary>
    /// A soft 440 Hz sine of 70 milliseconds, for a progress bar: played at a pitch that rises with the progress, so one clip serves every step.
    /// It peaks about 16 dB below the menu click, with half-sine fades of 8 milliseconds in and 50 out, so it has no click of its own at either end.
    /// </summary>
    public static SoundClip ProgressBeep(AudioEngine audio) =>
        s_progressBeep ??= audio.Clips.Add("generated/progress-beep", Sine(440f, seconds: 0.07f, peak: 0.076f, fadeIn: 0.008f, fadeOut: 0.05f), channels: 1, SampleRate);

    /// <summary>A mono sine wave, rising from silence over <paramref name="fadeIn"/> seconds and falling back over the last <paramref name="fadeOut"/>, along a quarter sine each way.</summary>
    private static float[] Sine(float frequency, float seconds, float peak, float fadeIn, float fadeOut)
    {
        var samples = new float[(int)(seconds * SampleRate)];
        float fadeOutStart = seconds - fadeOut;
        for (int i = 0; i < samples.Length; i++)
        {
            float t = i / (float)SampleRate;
            float envelope = t < fadeIn ? MathF.Sin(MathF.PI / 2f * t / fadeIn)
                : t > fadeOutStart ? MathF.Cos(MathF.PI / 2f * (t - fadeOutStart) / fadeOut)
                : 1f;
            samples[i] = peak * envelope * MathF.Sin(2f * MathF.PI * frequency * t);
        }
        return samples;
    }
}
