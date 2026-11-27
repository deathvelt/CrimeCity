using System.Numerics;

namespace CrimeCity.Shared.Physics;

/// <summary>Where an entity is. The world's axes are X east, Y north and Z up, so a character's position is the point between its feet.</summary>
public class Transform : IComponent
{
    public Vector3 Position;
    public float Rotation;
    public Vector3 Scale;
    public Transform(Vector3 position, float rotation = 0f, Vector3? scale = null)
    {
        Position = position;
        Rotation = rotation;
        Scale = scale ?? Vector3.One;
    }
}
