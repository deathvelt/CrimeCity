using System.Numerics;
using CrimeCity.Shared.Classes;
using CrimeCity.Shared.Maps;

namespace CrimeCity.Shared.Physics;

/// <summary>Published on an entity's event bus when it comes down onto something, with what it landed on and how fast it was falling, a negative number.</summary>
public readonly struct EvtOnGrounded(TerrainType landedOn, float vel) : IEvent
{
    public readonly TerrainType LandedOn = landedOn;
    public readonly float Velocity = vel;
}

public sealed class PhysicsSystem
{
    /// <summary>The axes by number, as <see cref="Vector3"/>'s indexer takes them.</summary>
    public const int X = 0, Y = 1, Z = 2;

    // How far an edge is nudged before it's floored to a tile, so a body resting exactly on a tile boundary counts as on its own side of it.
    private const float Epsilon = 0.001f;

    private readonly List<BaseGameEntity> _entities = [];
    public IReadOnlyList<BaseGameEntity> Entities => _entities;

    public void AddEntity(BaseGameEntity entity) => _entities.Add(entity);

    public void RemoveEntity(BaseGameEntity entity) => _entities.Remove(entity);

    public void Step(float deltaTime)
    {
        foreach (BaseGameEntity entity in _entities)
            Step(entity, deltaTime);
    }

    public void Step(BaseGameEntity entity, float deltaTime)
    {
        if (entity.GetComponent<RigidBody>() is not RigidBody body)
            return;
        Transform transform = entity.Transform;
        BoundingBoxCollider? box = entity.GetComponent<ICollider>() as BoundingBoxCollider;
        body.WasGrounded = body.IsGrounded;
        body.IsGrounded = IsGrounded(entity);

        body.Integrate(deltaTime);
        // Each axis is swept on its own, so a body moving diagonally into a wall stops along one axis and slides along the other. Each sweep starts from where the last one left the body, so the order is part of the rule: falling settles first, then the two ground axes.
        Sweep(Z, deltaTime, entity, transform, body, box);
        Sweep(Y, deltaTime, entity, transform, body, box);
        Sweep(X, deltaTime, entity, transform, body, box);
        entity.Map.Spatial.Update(entity);
    }

    /// <summary>
    /// Moves the body along one axis by its velocity on that axis, stopping it flush against the first solid block in its way and keeping it inside the map.
    /// The body's other two axes only decide which blocks it sweeps through, so the same code serves all three directions.
    /// </summary>
    public void Sweep(int axis, float deltaTime, BaseGameEntity entity, Transform transform, RigidBody body, BoundingBoxCollider? collider = null)
    {
        float velocity = body.Velocity[axis];
        if (MathF.Abs(velocity) < 0.0001f)
            return;
        Map map = entity.Map;
        int crossA = (axis + 1) % 3, crossB = (axis + 2) % 3;

        // Without a collider the body is a point, so its leading edge is its origin.
        Vector3 position = transform.Position;
        Vector3 min = collider?.Min ?? position, max = collider?.Max ?? position;
        float start = velocity > 0 ? max[axis] : min[axis];
        float end = start + velocity * deltaTime;
        int direction = Math.Sign(velocity);

        // The leading edge is nudged back inside the body before flooring, so an edge resting exactly on a tile boundary starts from its own tile and the first tile tested is the one it touches. The sides are nudged inward the same way, so a body exactly as wide as a gap fits through it, and feet resting on a floor don't count the floor as in the way.
        int startTile = (int)MathF.Floor(start - direction * Epsilon);
        int endTile = (int)MathF.Floor(end);
        var (aFirst, aLast) = Covered(min[crossA], max[crossA], collider is null);
        var (bFirst, bLast) = Covered(min[crossB], max[crossB], collider is null);

        Span<int> tile = stackalloc int[3];
        bool blocked = false;
        for (int i = startTile + direction; direction > 0 ? i <= endTile : i >= endTile; i += direction)
        {
            tile[axis] = i;
            for (int a = aFirst; a <= aLast && !blocked; a++)
            {
                tile[crossA] = a;
                for (int b = bFirst; b <= bLast && !blocked; b++)
                {
                    tile[crossB] = b;
                    blocked = map.IsSolid(tile[X], tile[Y], tile[Z]);
                }
            }
            if (!blocked)
                continue;

            // The block's near face is i when moving forward and i + 1 when moving back. The origin is placed as far behind that face as it was behind the leading edge, which holds whatever the box's offset or anchor.
            float face = direction > 0 ? i : i + 1;
            transform.Position[axis] = face - (start - position[axis]);
            body.Velocity[axis] = 0f;
            if (axis == Z && direction < 0)
                Land(entity, body, velocity);
            break;
        }

        if (!blocked)
            transform.Position[axis] += velocity * deltaTime;

        // Clamping to the map also stops the body, so one resting against the world's edge doesn't keep pressing into it. The bottom of the map is a floor of its own.
        var (mapMin, mapMax) = axis switch
        {
            X => (map.MinX, map.MaxX),
            Y => (map.MinY, map.MaxY),
            _ => (map.MinZ, map.MaxZ),
        };
        float clamped = Math.Clamp(transform.Position[axis], mapMin, mapMax);
        if (clamped != transform.Position[axis])
        {
            transform.Position[axis] = clamped;
            body.Velocity[axis] = 0f;
            if (axis == Z && direction < 0)
                Land(entity, body, velocity);
        }
    }

    // The range of tiles a body covers across one axis, with its sides nudged inward, or the one tile a point is in.
    private static (int First, int Last) Covered(float min, float max, bool isPoint) =>
        isPoint
            ? ((int)MathF.Floor(min), (int)MathF.Floor(min))
            : ((int)MathF.Floor(min + Epsilon), (int)MathF.Floor(max - Epsilon));

    private void Land(BaseGameEntity entity, RigidBody body, float velocity)
    {
        body.IsGrounded = true;
        entity.Publish(new EvtOnGrounded(GroundUnder(entity), velocity));
    }

    /// <summary>True if the entity is standing on a block or on the bottom of the map.</summary>
    public bool IsGrounded(BaseGameEntity entity) =>
        GroundUnder(entity) != TerrainType.Air || Feet(entity) <= entity.Map.MinZ + Epsilon;

    /// <summary>
    /// The block the entity stands on, or Air when there's nothing under it.
    /// With a box, every block under its footprint counts, since a character whose centre is just past a ledge still stands on the block under its far edge. The block under the centre is checked first, so a fully supported character reports the surface it's centred on.
    /// </summary>
    public TerrainType GroundUnder(BaseGameEntity entity)
    {
        Map map = entity.Map;
        Vector3 position = entity.Transform.Position;
        BoundingBoxCollider? box = entity.GetComponent<ICollider>() as BoundingBoxCollider;
        int z = (int)MathF.Floor(Feet(entity) - Epsilon);
        TerrainType centre = map.GetTile((int)MathF.Floor(position.X), (int)MathF.Floor(position.Y), z);
        if (centre != TerrainType.Air || box is null)
            return centre;

        Vector3 min = box.Min, max = box.Max;
        var (xFirst, xLast) = Covered(min.X, max.X, isPoint: false);
        var (yFirst, yLast) = Covered(min.Y, max.Y, isPoint: false);
        for (int y = yFirst; y <= yLast; y++)
        {
            for (int x = xFirst; x <= xLast; x++)
            {
                TerrainType tile = map.GetTile(x, y, z);
                if (tile != TerrainType.Air)
                    return tile;
            }
        }
        return TerrainType.Air;
    }

    private static float Feet(BaseGameEntity entity) =>
        (entity.GetComponent<ICollider>() as BoundingBoxCollider)?.Min.Z ?? entity.Transform.Position.Z;
}
