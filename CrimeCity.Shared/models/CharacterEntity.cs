using CrimeCity.Shared.Data;

namespace CrimeCity.Shared.Classes;

public class CharacterEntity : BaseGameEntity
{
    public required string Name;
    public override EntityType Type => EntityType.Character;
    public const float DefaultWalkSpeed = 2.85f;
    public const float DefaultRunSpeed = 3.90f;
    public float WalkSpeed { get; set; } = DefaultWalkSpeed;
    public float RunSpeed { get; set; } = DefaultRunSpeed;
    public int Health { get; set; } = 100;
    public int MaxHealth { get; set; } = 100;

    public CharacterMovementStateComponent MovementState =>
        GetComponent<IMovementStateComponent>() as CharacterMovementStateComponent
        ?? throw new InvalidOperationException($"Character {ID} has no movement state; was AddCharacterTemplate skipped?");

    public bool IsRunning
    {
        get => MovementState.IsRunning;
        set => MovementState.IsRunning = value;
    }

    public override void Update(float deltaTime)
    {
        if (Components is null)
            return;
        foreach (IComponent component in Components.Values)
            component.Update(deltaTime);
    }
}
