namespace CrimeCity.Shared;

public interface IEvent { }

public class EntityEventBus
{
    internal Dictionary<Type, List<Delegate>> _events = null!;
    public bool HasEvents => _events != null;

    public void Subscribe<T>(Action<T> handler)
    {
        if (!HasEvents) _events = new();
        var type = typeof(T);
        if (!_events.TryGetValue(type, out var list))
            _events[type] = list = new List<Delegate>();

        list.Add(handler);
    }

    public void Unsubscribe<T>(Action<T> eventHandler)
    {
        if (!HasEvents) return;
        var eventType = typeof(T);
        if (!_events.TryGetValue(eventType, out var list))
            return;
        list.Remove(eventHandler);
    }

    public void Publish<T>(T eventHandler)
    {
        if (!HasEvents) return;
        if (_events.TryGetValue(typeof(T), out var handlers))
        {
            foreach (var handler in handlers)
            {
                ((Action<T>)handler)(eventHandler);
            }
        }
    }
}