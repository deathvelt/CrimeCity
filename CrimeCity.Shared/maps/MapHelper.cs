using System.Numerics;

namespace CrimeCity.Shared.Maps;

/// <summary>
/// Chunk arithmetic. A chunk is a cube of 16 blocks a side, and its key packs the chunk's three coordinates into one long, 21 bits each, so a map's chunks live in one dictionary.
/// 21 signed bits reach a million chunks either way on each axis, sixteen million blocks, far beyond any map.
/// </summary>
public static class MapHelpers
{
    public const int ChunkSize = 16;
    public const int ChunkShift = 4;
    public const int ChunkMask = 15;

    private const int AxisBits = 21;
    private const long AxisMask = (1L << AxisBits) - 1;

    public static long PackCoords(int chunkX, int chunkY, int chunkZ) =>
        ((chunkX & AxisMask) << (2 * AxisBits)) | ((chunkY & AxisMask) << AxisBits) | (chunkZ & AxisMask);

    public static (int X, int Y, int Z) UnpackCoords(long packed) =>
        (SignExtend(packed >> (2 * AxisBits)), SignExtend(packed >> AxisBits), SignExtend(packed));

    // Shifting the axis's 21 bits to the top of the long and back down copies its sign bit into everything above it, which restores a negative coordinate.
    private static int SignExtend(long bits) => (int)((bits & AxisMask) << (64 - AxisBits) >> (64 - AxisBits));

    public static long WorldToChunkKey(int x, int y, int z) => PackCoords(x >> ChunkShift, y >> ChunkShift, z >> ChunkShift);

    public static long WorldToChunkKey(Vector3 position) =>
        WorldToChunkKey((int)MathF.Floor(position.X), (int)MathF.Floor(position.Y), (int)MathF.Floor(position.Z));

    public static (int LocalX, int LocalY, int LocalZ) WorldToLocal(int x, int y, int z) => (x & ChunkMask, y & ChunkMask, z & ChunkMask);

    public static Vector3 ChunkToWorldPosition(long chunkKey)
    {
        (int cx, int cy, int cz) = UnpackCoords(chunkKey);
        return new Vector3(cx << ChunkShift, cy << ChunkShift, cz << ChunkShift);
    }
}
