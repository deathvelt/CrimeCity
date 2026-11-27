using System.Numerics;
using CrimeCity.Shared.Data;
using CrimeCity.Shared.Physics;
using CrimeCity.Shared.Maps;
using Playmaker.Spatial;

namespace CrimeCity.Shared.Classes;

public abstract class BaseGameEntity : ISpatialObject
{
    public required int ID { get; init; }
    public abstract EntityType Type { get; }
    public required Map Map;
    public EntityEventBus EventBus = new();
    public Transform Transform = new(position: Vector3.Zero);
    public Dictionary<Type, IComponent>? Components = null;

    public AABB Bounds => GetComponent<ICollider>() is ICollider collider ? collider.Bounds : AABB.FromPoint(Transform.Position);

    public void Publish<T>(T eventHandler)
    {
        EventBus.Publish(eventHandler);
    }

    public bool AddComponent<T>(IComponent component) where T : IComponent
    {
        Components ??= new();
        bool res = Components.TryAdd(typeof(T), component);
        component.Initialize(this);
        return res;
    }

    public T? GetComponent<T>() where T : IComponent
    {
        Components ??= new();
        Components.TryGetValue(typeof(T), out var result);
        return result as T;
    }

    public virtual void Update(float deltaTime) { }

    /// <summary>
    /// This should be used for things this entity does before it's destroyed, whether it's a wall exploding into fragments or an npc dropping a corpse.
    /// </summary>
    public virtual void PreDestroy() { }
}
