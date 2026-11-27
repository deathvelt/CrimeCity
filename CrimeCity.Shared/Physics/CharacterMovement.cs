using System.Numerics;
using CrimeCity.Shared.Data;

namespace CrimeCity.Shared.Physics;

public static class CharacterMovement
{
    /// <summary>Turns one step's input into what the rigid body aims for: the direction across the ground, and walking or running speed.</summary>
    public static void Apply(in InputState input, RigidBody rigidBody, CharacterMovementStateComponent movement, float walkSpeed, float runSpeed)
    {
        Vector2 direction = input.Direction;
        movement.IsRunning = input.Buttons.HasFlag(InputButtons.Run);
        movement.IsMoving = direction != Vector2.Zero;
        rigidBody.TargetSpeed = movement.IsRunning ? runSpeed : walkSpeed;
        rigidBody.InputForce = direction;
        if (movement.IsMoving)
            movement.Facing = Vector2.Normalize(direction);
    }
}
