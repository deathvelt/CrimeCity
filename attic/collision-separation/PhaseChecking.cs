using System.Diagnostics;
using System.Numerics;
using DreamscapeRPG.Shared.Classes;

namespace DreamscapeRPG.Shared.Physics;

public struct ContactManifold(BaseGameEntity a, BaseGameEntity b, Vector2 normal, float depth)
{
    public BaseGameEntity A = a;
    public BaseGameEntity B = b;
    public Vector2 Normal = normal;    // direction to push A to separate them
    public float Depth = depth;       // how deeply they're overlapping
    public bool IsValid = true;      // did a collision actually occur
}

public partial class PhysicsSystem
{
    // Reused across ticks. This path ran once per tick and allocated a HashSet plus two Lists every time,
    // which is conspicuous next to a game thread that otherwise allocates ~13 KB/s.
    private readonly HashSet<(int, int)> _pairsSeen = new();
    private readonly HashSet<(int, int)> _overlapping = new();
    private readonly List<(BaseGameEntity, BaseGameEntity)> _pairBuffer = new();
    private readonly List<BaseGameEntity> _queryBuffer = new();
    private readonly List<ContactManifold> _manifoldBuffer = new();
    private int _lastCandidateCount;

    /// <summary>
    /// Runs the whole entity-vs-entity path: acquire pairs, compute manifolds, separate. Instrumented end
    /// to end by <see cref="CollisionProbe"/>.
    /// <para>
    /// <paramref name="iterations"/> re-runs narrow phase and resolution over the same pair list. One pass
    /// fully separates an isolated pair, but with three or more bodies piled together, separating one pair
    /// can push a body into another; each extra pass mops that up. Two to four is typical.
    /// </para>
    /// </summary>
    public void ResolveCollisions(int iterations = 1)
    {
        CollisionProbe.BeginTick(_entities.Count);

        long t0 = Stopwatch.GetTimestamp();
        List<(BaseGameEntity, BaseGameEntity)> pairs = BroadPhaseCheck();
        CollisionProbe.RecordBroadphase(_lastCandidateCount, pairs.Count, Stopwatch.GetTimestamp() - t0);

        VerifyBroadphase();

        for (int i = 0; i < iterations; i++)
        {
            long t1 = Stopwatch.GetTimestamp();
            List<ContactManifold> manifolds = NarrowPhase(pairs, _manifoldBuffer);
            CollisionProbe.RecordNarrowphase(Stopwatch.GetTimestamp() - t1);

            if (manifolds.Count == 0)
                break;

            long t2 = Stopwatch.GetTimestamp();
            ManifoldResolution(manifolds);
            CollisionProbe.RecordResolveCost(Stopwatch.GetTimestamp() - t2);
        }

        CheckResiduals(pairs);
    }

    /// <summary>
    /// Pairs whose colliders currently overlap. The returned list is a reused buffer, valid only until the
    /// next call.
    /// </summary>
    public List<(BaseGameEntity, BaseGameEntity)> BroadPhaseCheck()
    {
        _pairsSeen.Clear();
        _overlapping.Clear();
        _pairBuffer.Clear();
        _lastCandidateCount = 0;

        foreach (var entity in _entities)
        {
            if (entity.GetComponent<ICollider>() is not ICollider entityCollider)
                continue;

            var entityBounds = entityCollider.Bounds;
            _queryBuffer.Clear();
            entity.Map.Spatial.Query(entityBounds, _queryBuffer);

            foreach (var otherEntity in _queryBuffer)
            {
                if (otherEntity == entity || otherEntity.GetComponent<ICollider>() is not ICollider otherCollider)
                    continue;

                int id1 = Math.Min(entity.ID, otherEntity.ID);
                int id2 = Math.Max(entity.ID, otherEntity.ID);

                if (!_pairsSeen.Add((id1, id2)))
                    continue;

                _lastCandidateCount++;

                if (entityBounds.Intersects(otherCollider.Bounds))
                {
                    _pairBuffer.Add((entity, otherEntity));
                    _overlapping.Add((id1, id2));
                }
            }
        }

        return _pairBuffer;
    }

    /// <summary>
    /// Compares the broadphase against an exhaustive O(n^2) sweep and counts overlaps it failed to report.
    /// <para>
    /// This exists because an acquisition failure and a resolution failure feel identical while playing —
    /// both read as "I can push through people" — but nothing downstream can compensate for a pair that is
    /// never offered. A nonzero miss count means the resolution code is innocent.
    /// </para>
    /// </summary>
    [Conditional("DREAMSCAPE_TELEMETRY")]
    private void VerifyBroadphase()
    {
        if (!CollisionProbe.VerifyBroadphase) return;

        long t = Stopwatch.GetTimestamp();
        int trueOverlaps = 0, missed = 0;

        for (int i = 0; i < _entities.Count; i++)
        {
            if (_entities[i].GetComponent<ICollider>() is not ICollider ca) continue;
            var boundsA = ca.Bounds;

            for (int j = i + 1; j < _entities.Count; j++)
            {
                if (_entities[j].GetComponent<ICollider>() is not ICollider cb) continue;
                if (!boundsA.Intersects(cb.Bounds)) continue;

                trueOverlaps++;
                int id1 = Math.Min(_entities[i].ID, _entities[j].ID);
                int id2 = Math.Max(_entities[i].ID, _entities[j].ID);
                if (!_overlapping.Contains((id1, id2)))
                    missed++;
            }
        }

        CollisionProbe.RecordVerification(trueOverlaps, missed, Stopwatch.GetTimestamp() - t);
    }

    /// <summary>Re-tests every pair after resolution; anything still overlapping was not separated.</summary>
    [Conditional("DREAMSCAPE_TELEMETRY")]
    private void CheckResiduals(List<(BaseGameEntity, BaseGameEntity)> pairs)
    {
        foreach (var (a, b) in pairs)
        {
            if (a.GetComponent<ICollider>() is not ICollider ca || b.GetComponent<ICollider>() is not ICollider cb)
                continue;
            // record: false — this is a verification pass, and counting its manifolds would inflate the
            // narrow-phase totals by however many solver iterations ran.
            if (TryComputeManifold(a, ca, b, cb, out ContactManifold m, record: false))
                CollisionProbe.RecordResidual(m.Depth);
        }
    }

    public static List<ContactManifold> NarrowPhase(List<(BaseGameEntity, BaseGameEntity)> candidates)
        => NarrowPhase(candidates, new List<ContactManifold>());

    public static List<ContactManifold> NarrowPhase(
        List<(BaseGameEntity, BaseGameEntity)> candidates, List<ContactManifold> into)
    {
        into.Clear();
        foreach (var (entityA, entityB) in candidates)
        {
            if (entityA.GetComponent<ICollider>() is not ICollider colliderA
             || entityB.GetComponent<ICollider>() is not ICollider colliderB)
                continue;

            if (TryComputeManifold(entityA, colliderA, entityB, colliderB, out var manifold))
                into.Add(manifold);
        }
        return into;
    }

    /// <summary>Overlap at or below this counts as touching rather than penetrating.</summary>
    private const float ContactEpsilon = 1e-4f;

    public static bool TryComputeManifold(BaseGameEntity entityA, ICollider colliderA, BaseGameEntity entityB, ICollider colliderB, out ContactManifold manifold, bool record = true)
    {
        manifold = default;
        Vector2 normal;
        float penetration;
        var boundsA = colliderA.Bounds;
        var boundsB = colliderB.Bounds;

        float overlapX = MathF.Min(boundsA.Max.X, boundsB.Max.X) - Math.Max(boundsA.Min.X, boundsB.Min.X);
        float overlapY = MathF.Min(boundsA.Max.Y, boundsB.Max.Y) - Math.Max(boundsA.Min.Y, boundsB.Min.Y);

        // Testing against zero treated two bodies resting in exact contact as still penetrating, which
        // both reported a phantom residual overlap and asked the solver to separate a depth of 0.0.
        if (overlapX <= ContactEpsilon || overlapY <= ContactEpsilon)
            return false;

        bool axisIsX = overlapX < overlapY;
        if (axisIsX)
        {
            normal = new Vector2(boundsA.Center.X < boundsB.Center.X ? -1 : 1, 0);
            penetration = overlapX;
        }
        else
        {
            normal = new Vector2(0, boundsA.Center.Y < boundsB.Center.Y ? -1 : 1);
            penetration = overlapY;
        }

        manifold = new ContactManifold(entityA, entityB, normal: normal, depth: penetration);
        CollisionProbe.RecordManifold(axisIsX, penetration);
        return true;
    }
}
