namespace CrimeCity.Shared.Physics;

/// <summary>The fixed simulation step the game advances physics by.</summary>
/// <remarks>Stepping by a fixed amount rather than by each frame's length makes movement and falling come out the same at any frame rate.</remarks>
public static class FixedStep
{
    public const int TicksPerSecond = 60;
    public const float Seconds = 1f / TicksPerSecond;
}
