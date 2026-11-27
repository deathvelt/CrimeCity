using System.Numerics;

namespace CrimeCity.Shared.Physics;

public class RigidBody : IComponent
{
    public Vector3 Velocity;
    public Vector3 AccumulatedForces;
    /// <summary>The way input is pushing the body across the ground, X east and Y north. A length over 1 is scaled down to 1, so two arrows held together move diagonally no faster than one.</summary>
    public Vector2 InputForce = Vector2.Zero;
    /// <summary>The ground speed input drives the body towards, walking or running.</summary>
    public float TargetSpeed;
    public float MaxSpeed = 7.5f;
    public float Mass = 1.0f;
    public float Damping = 7f;
    public bool WasGrounded = true;
    public bool IsGrounded = true;
    public bool EffectedByGravity = true;
    /// <summary>Acceleration along Z while the body isn't standing on anything, in metres per second squared.</summary>
    public float Gravity = -9.81f;
    public bool IsKinematic = false;

    public float GroundAcceleration = 15f;
    public float GroundDeceleration = 25f;
    public float AirAcceleration = 5f;
    public float AirDeceleration = 15f;

    public RigidBody(Vector3? velocity, float mass, float maxSpeed, bool isKinematic = false)
    {
        Velocity = velocity ?? Vector3.Zero;
        Mass = mass;
        MaxSpeed = maxSpeed;
        IsKinematic = isKinematic;
    }

    public void AddForce(Vector3 force) => AccumulatedForces += force;
    public void AddImpulse(Vector3 impulse) => Velocity += impulse / Mass;

    public void Integrate(float deltaTime)
    {
        const float velocityEpsilon = 0.001f;
        if (!IsGrounded && EffectedByGravity)
            Velocity.Z += Gravity * deltaTime;

        if (!IsKinematic)
        {
            // Ground movement works on the X and Y velocity as one vector, so the body turns and stops along a straight line rather than each axis catching up on its own. Z is left to gravity and forces.
            Vector2 direction = InputForce.LengthSquared() > 1f ? Vector2.Normalize(InputForce) : InputForce;
            Vector2 desired = direction * TargetSpeed;
            Vector2 ground = new(Velocity.X, Velocity.Y);
            bool speedingUp = desired.LengthSquared() > ground.LengthSquared();

            float acceleration = IsGrounded
                ? (speedingUp ? GroundAcceleration : GroundDeceleration)
                : (speedingUp ? AirAcceleration : AirDeceleration);

            Vector2 difference = desired - ground;
            float maxChange = acceleration * deltaTime;
            float distance = difference.Length();
            if (distance > maxChange)
                difference *= maxChange / distance;
            ground += difference;

            if (InputForce == Vector2.Zero)
                ground *= MathF.Exp(-Damping * deltaTime);

            Velocity.X = ground.X;
            Velocity.Y = ground.Y;
            Velocity += AccumulatedForces / Mass * deltaTime;
        }

        if (MathF.Abs(Velocity.X) < velocityEpsilon)
            Velocity.X = 0f;
        if (MathF.Abs(Velocity.Y) < velocityEpsilon)
            Velocity.Y = 0f;
        if (MathF.Abs(Velocity.Z) < velocityEpsilon)
            Velocity.Z = 0f;
        AccumulatedForces = Vector3.Zero;
    }
}
