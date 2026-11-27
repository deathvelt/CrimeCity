using CrimeCity.Controllers;
using CrimeCity.Shared.Classes;
using Spear.AudioSystem.OpenAl;

namespace CrimeCity.Classes;

public class Entity(AudioEngine audio) : CharacterEntity
{
    /// <summary>The character the listener rides on, whose own sounds play from the head instead of a point in the world.</summary>
    public bool IsListener = false;
    public IController? Controller;

    /// <summary>How high above the feet the ears are, in metres.</summary>
    public const float EarHeight = 1.7f;

    // The listener always faces north, so the arrows keep their meaning: up is ahead, right is to the right.
    private static readonly Vector3 North = SoundOptions.ToAudio(Vector3.UnitY);
    private static readonly Vector3 Up = SoundOptions.ToAudio(Vector3.UnitZ);

    public override void Update(float deltaTime)
    {
        if (IsListener)
        {
            Vector3 ears = Transform.Position + new Vector3(0f, 0f, EarHeight);
            audio.Listener = new Listener(SoundOptions.ToAudio(ears), North, Up, Vector3.Zero);
        }

        base.Update(deltaTime);
    }
}

public class Player : Entity
{
    private readonly ITts _tts;
    public Buffers Buffers;
    public override EntityType Type => EntityType.Player;

    public Player(ITts tts, AudioEngine audio) : base(audio)
    {
        _tts = tts;
        Buffers = new(_tts);
    }


    public void SayAndLog(string text, MessageBuffer buffer)
    {
        _tts.Speak(text);
        Buffers.LogToBuffer(text, buffer);
    }
}
