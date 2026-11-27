using System.Numerics;

namespace CrimeCity.Shared.Maps;

/// <summary>A box of blocks, inclusive at both ends on every axis, so 0 to 0 is the one block from 0 to 1.</summary>
public readonly record struct CoordinateRange(int MinX, int MaxX, int MinY, int MaxY, int MinZ, int MaxZ)
{
    /// <summary>The box's size in metres, counting each block as a whole metre.</summary>
    public Vector3 Size => new(MaxX - MinX + 1, MaxY - MinY + 1, MaxZ - MinZ + 1);

    public Vector3 Center => new Vector3(MinX, MinY, MinZ) + Size / 2f;
}

/// <summary>A cube of blocks, <see cref="Size"/> on a side, stored in one array a row of X at a time, rows stacked along Y, then layers up Z.</summary>
public sealed class Chunk
{
    public const int Size = MapHelpers.ChunkSize;
    public readonly TerrainType[] Blocks = new TerrainType[Size * Size * Size];
    public bool IsEmpty { get; private set; } = true;

    /// <summary>What a missing chunk reads as: nothing but Air. Shared, so it must never be written to.</summary>
    public static readonly Chunk EmptyChunk = new();

    private static int Index(int x, int y, int z) => (z * Size + y) * Size + x;

    public TerrainType GetTile(int x, int y, int z)
    {
        if ((uint)x >= Size || (uint)y >= Size || (uint)z >= Size)
            return TerrainType.Air;
        return Blocks[Index(x, y, z)];
    }

    public void SetTile(int x, int y, int z, TerrainType tile)
    {
        Blocks[Index(x, y, z)] = tile;
        if (tile != TerrainType.Air)
            IsEmpty = false;
    }

    public ReadOnlySpan<TerrainType> GetRow(int x, int y, int z, int length) => Blocks.AsSpan(Index(x, y, z), length);

    public void FillRow(int x, int y, int z, int length, TerrainType tile)
    {
        Blocks.AsSpan(Index(x, y, z), length).Fill(tile);
        if (tile != TerrainType.Air)
            IsEmpty = false;
    }
}
