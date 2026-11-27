using CrimeCity.Shared.Classes;
using CrimeCity.Shared.Physics;
using CrimeCity.Shared.Utils;

namespace CrimeCity.Shared.Managers;

/// <summary>
/// Spawns and destroys game entities, meaning anything in the world that isn't terrain, like characters.
/// Spawning is left to the game's subclass, in a factory pattern, because one kind of entity needs different constructor arguments from another. The bookkeeping every entity shares is here: adding it to physics and its map's spatial index, and taking it out of both again.
/// </summary>
public abstract class EntityManager(PhysicsSystem physics, IdAllocator ids)
{
    public Dictionary<int, BaseGameEntity> Objects { get; } = [];
    public HashSet<int> Updateables { get; } = [];
    protected readonly PhysicsSystem _physicsSystem = physics;
    /// <summary>Where spawned entities get their IDs.</summary>
    protected readonly IdAllocator Ids = ids;

    public event Action<BaseGameEntity>? OnDestroyed;

    // The entity already carries its allocated ID, and a duplicate throws because two live entities sharing an ID is a bug.
    public int Add(BaseGameEntity obj, bool updateable = false)
    {
        Objects.Add(obj.ID, obj);
        if (updateable)
            Updateables.Add(obj.ID);
        _physicsSystem.AddEntity(obj);
        obj.Map.Spatial.Insert(obj);
        return obj.ID;
    }

    public BaseGameEntity? TryGet(int id)
    {
        Objects.TryGetValue(id, out BaseGameEntity? entity);
        return entity;
    }

    /// <summary>Takes the entity out of everything <see cref="Add"/> put it in, after giving it its <see cref="BaseGameEntity.PreDestroy"/>.</summary>
    public bool Destroy(int id)
    {
        if (!Objects.Remove(id, out BaseGameEntity? obj))
            return false;

        obj.PreDestroy();
        obj.Map.Spatial.Remove(obj);
        _physicsSystem.RemoveEntity(obj);
        Updateables.Remove(id);
        OnDestroyed?.Invoke(obj);
        return true;
    }

    public void Update(float deltaTime)
    {
        foreach (int id in Updateables)
            Objects[id].Update(deltaTime);
    }
}
