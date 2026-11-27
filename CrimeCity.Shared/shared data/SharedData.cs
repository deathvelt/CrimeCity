using System.Numerics;

namespace CrimeCity.Shared.Data;

public enum EntityType : byte
{
    Entity,
    Character,
    Player,
}

/// <summary>The buttons held during one simulation step, one bit each.</summary>
[Flags]
public enum InputButtons : byte
{
    None = 0,
    Left = 1 << 0,
    Right = 1 << 1,
    Back = 1 << 2,
    Front = 1 << 3,
    Run = 1 << 4,
}

/// <summary>Everything a player did on one step. Left and right move west and east, front and back move north and south; opposite buttons held together cancel out.</summary>
public readonly struct InputState(InputButtons buttons)
{
    public readonly InputButtons Buttons = buttons;

    /// <summary>1 for east, -1 for west, 0 for neither.</summary>
    public sbyte Horizontal => (sbyte)((Buttons.HasFlag(InputButtons.Right) ? 1 : 0) - (Buttons.HasFlag(InputButtons.Left) ? 1 : 0));

    /// <summary>1 for north, -1 for south, 0 for neither.</summary>
    public sbyte FrontBack => (sbyte)((Buttons.HasFlag(InputButtons.Front) ? 1 : 0) - (Buttons.HasFlag(InputButtons.Back) ? 1 : 0));

    /// <summary>The way the buttons push across the ground, X east and Y north. A diagonal is (1, 1), longer than 1; the rigid body scales it down.</summary>
    public Vector2 Direction => new(Horizontal, FrontBack);
}
