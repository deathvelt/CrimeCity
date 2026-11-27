using System.Numerics;

namespace CrimeCity.Shared.Data;

public abstract class IMovementStateComponent : IComponent;

public class CharacterMovementStateComponent(bool isRunning = false, bool isMoving = false) : IMovementStateComponent
{
    public bool IsRunning = isRunning;
    public bool IsMoving = isMoving;
    /// <summary>The way the character last moved across the ground, a unit vector with X east and Y north. Characters start facing north.</summary>
    public Vector2 Facing = new(0, 1);
}
