namespace CrimeCity.Shared.Utils;

/// <summary>
/// Hands out unique IDs for a session's entities.
/// IDs start at 1, leaving 0 free to mean "no ID", and are never reused, so anything still holding the ID of a destroyed entity can't land on a new one that inherited its number.
/// Allocation is thread-safe.
/// </summary>
public sealed class IdAllocator
{
    private int _lastId;

    public int Allocate() => Interlocked.Increment(ref _lastId);
}
