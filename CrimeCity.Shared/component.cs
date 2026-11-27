using CrimeCity.Shared.Classes;

namespace CrimeCity.Shared;

public abstract class IComponent
{
    public bool IsUpdateable { get; set; } = false;
    public virtual void Initialize(BaseGameEntity entity) { }
    public virtual void Update(float deltaTime) { }
}