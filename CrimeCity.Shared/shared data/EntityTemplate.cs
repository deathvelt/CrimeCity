using System.Numerics;
using CrimeCity.Shared.Classes;
using CrimeCity.Shared.Physics;

namespace CrimeCity.Shared.Data;

public static class EntityTemplate
{
    /// <summary>A character's box: 0.6 metres wide and deep, 1.8 tall, standing on its transform. Spawn placement uses it to test whether a character fits.</summary>
    public static readonly Vector3 CharacterSize = new(0.6f, 0.6f, 1.8f);

    public static void AddCharacterTemplate(BaseGameEntity entity, Vector3 initialVelocity = default, bool isKinematic = false)
    {
        BoundingBoxCollider characterShape = new(transform: entity.Transform, size: CharacterSize);
        RigidBody rigidBody = new(velocity: initialVelocity, mass: 1.0f, maxSpeed: 30.0f, isKinematic: isKinematic);
        entity.AddComponent<ICollider>(characterShape);
        entity.AddComponent<RigidBody>(rigidBody);
        entity.AddComponent<IMovementStateComponent>(new CharacterMovementStateComponent());
    }
}
