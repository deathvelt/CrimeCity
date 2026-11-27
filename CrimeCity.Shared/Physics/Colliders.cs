using System.Numerics;
using Playmaker.Spatial;

namespace CrimeCity.Shared.Physics;

public abstract class ICollider : IComponent
{
    public abstract Vector3 Center { get; }
    public abstract AABB Bounds { get; }
    public bool BroadPhaseCheck(ICollider other) => Bounds.Intersects(other.Bounds);
}

public sealed class SphereCollider : ICollider
{
    public Vector3 Position { get; set; }
    public float Radius { get; set; }
    public override Vector3 Center => Position;
    public override AABB Bounds => new(Center - new Vector3(Radius), Center + new Vector3(Radius));

    public bool IsCollidingWith(SphereCollider sphere)
    {
        float distanceSquared = (Center - sphere.Center).LengthSquared();
        float radiusSum = Radius + sphere.Radius;
        return distanceSquared <= radiusSum * radiusSum;
    }
}

/// <param name="size">Width east to west, depth north to south, and height.</param>
public sealed class BoundingBoxCollider(Transform transform, Vector3 size) : ICollider
{
    public Transform Transform { get; set; } = transform;
    public Vector3 Position => Transform.Position;
    public Vector3 Size { get; set; } = size;
    public Vector3 Offset { get; set; }

    public override AABB Bounds => new(Min, Max);

    // The box stands on the transform plus its offset: centred on it across the ground and rising from it by its height, so a character's position is where its feet are.
    public Vector3 Min => Transform.Position + Offset - new Vector3(Size.X / 2f, Size.Y / 2f, 0f);
    public Vector3 Max => Transform.Position + Offset + new Vector3(Size.X / 2f, Size.Y / 2f, Size.Z);
    public override Vector3 Center => (Min + Max) / 2f;

    public bool Intersects(AABB other)
    {
        Vector3 min = Min, max = Max;
        return !(max.X < other.Min.X || min.X > other.Max.X ||
            max.Y < other.Min.Y || min.Y > other.Max.Y ||
            max.Z < other.Min.Z || min.Z > other.Max.Z);
    }

    public bool Contains(Vector3 point)
    {
        Vector3 min = Min, max = Max;
        return point.X >= min.X && point.X <= max.X &&
            point.Y >= min.Y && point.Y <= max.Y &&
            point.Z >= min.Z && point.Z <= max.Z;
    }

    public bool Contains(AABB other)
    {
        Vector3 min = Min, max = Max;
        return other.Min.X >= min.X && other.Max.X <= max.X &&
            other.Min.Y >= min.Y && other.Max.Y <= max.Y &&
            other.Min.Z >= min.Z && other.Max.Z <= max.Z;
    }
}
