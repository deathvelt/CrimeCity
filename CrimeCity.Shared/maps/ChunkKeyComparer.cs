namespace CrimeCity.Shared.Maps;

/// <summary>Hashes packed chunk keys for every dictionary and set keyed by them. A long's own hash XORs its two halves, which for a chunk key is chunkX ^ chunkY, so a map's thousands of chunks share a few dozen hash codes and each lookup walks a chain of them.</summary>
public sealed class ChunkKeyComparer : IEqualityComparer<long>
{
    public static readonly ChunkKeyComparer Instance = new();

    private ChunkKeyComparer() { }

    public bool Equals(long a, long b) => a == b;

    // Fibonacci hashing: multiplying by 2^64 over the golden ratio carries every bit of the key into the top half, which is the part kept.
    public int GetHashCode(long key) => (int)(((ulong)key * 0x9E3779B97F4A7C15UL) >> 32);
}
