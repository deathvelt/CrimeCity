using System.Numerics;
using DreamscapeRPG.Shared.Classes;

namespace DreamscapeRPG.Shared.Physics;

public partial class PhysicsSystem
{
    /// <summary>
    /// Separation writes positions directly, after the terrain pass has already run and clamped. Without
    /// this, a shove could place a body outside the world — one was pushed to x = -1, where no chunk
    /// exists, so every tile read returned air and it fell forever.
    /// </summary>
    private static void ClampToMap(BaseGameEntity entity)
    {
        var map = entity.Map;
        entity.Transform.Position.X = Math.Clamp(entity.Transform.Position.X, map.MinX, map.MaxX);
        entity.Transform.Position.Y = Math.Clamp(entity.Transform.Position.Y, map.MinY, map.MaxY);
    }

    public void ManifoldResolution(List<ContactManifold> candidates)
    {
        foreach (var candidate in candidates)
        {
            if (IsClient == false)
            {
                if (candidate.A.GetComponent<RigidBody>() is not RigidBody rbA
                || candidate.B.GetComponent<RigidBody>() is not RigidBody rbB)
                    continue;

                candidate.A.Transform.Position += candidate.Normal * (candidate.Depth * 0.5f);
                candidate.B.Transform.Position -= candidate.Normal * (candidate.Depth * 0.5f);
                float velA = Vector2.Dot(rbA.Velocity, candidate.Normal);
                if (velA < 0) // A is moving against the normal, i.e. into B
                    rbA.Velocity -= candidate.Normal * velA;

                float velB = Vector2.Dot(rbB.Velocity, candidate.Normal);
                if (velB > 0) // B is moving with the normal, i.e. into A (note the flipped sign)
                    rbB.Velocity -= candidate.Normal * velB;

                ClampToMap(candidate.A);
                ClampToMap(candidate.B);

                CollisionProbe.RecordResolution(candidate.Depth, MathF.Abs(velA < 0 ? velA : 0) + MathF.Abs(velB > 0 ? velB : 0));
            }
            else
            {
                if (_local.GetComponent<RigidBody>() is not RigidBody localRigidBody) continue;

                bool localIsA = candidate.A == _local;
                bool localIsB = candidate.B == _local;

                if (!localIsA && !localIsB) continue;

                Vector2 pushDirection = localIsA ? candidate.Normal : -candidate.Normal;

                _local.Transform.Position += pushDirection * (candidate.Depth * 0.5f);

                float velAlongNormal = Vector2.Dot(localRigidBody.Velocity, pushDirection);
                if (velAlongNormal < 0)
                    localRigidBody.Velocity -= pushDirection * velAlongNormal;

                ClampToMap(_local);

                CollisionProbe.RecordResolution(candidate.Depth * 0.5f, MathF.Abs(velAlongNormal < 0 ? velAlongNormal : 0));
            }
        }
    }
}