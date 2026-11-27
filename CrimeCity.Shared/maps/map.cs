using System.Runtime.InteropServices;
using Playmaker.Spatial;
using CrimeCity.Shared.Classes;

namespace CrimeCity.Shared.Maps;

/// <summary>
/// A world of blocks, X east, Y north and Z up, held in chunks that are only created where something has been placed. Every block a body can't pass through is solid; Air is open space.
/// The bounds are where bodies are kept inside, not how far blocks may go.
/// </summary>
public class Map
{
    public readonly string Name;
    public readonly int MinX, MaxX, MinY, MaxY, MinZ, MaxZ;
    public readonly SpatialPartition<BaseGameEntity> Spatial = new();
    private readonly Dictionary<long, Chunk> _chunks = new(ChunkKeyComparer.Instance);
    private readonly List<SoundSourceDefinition> _soundSources = [];

    public Map(string name, int minX, int maxX, int minY, int maxY, int minZ, int maxZ)
    {
        Name = name;
        MinX = minX;
        MaxX = maxX;
        MinY = minY;
        MaxY = maxY;
        MinZ = minZ;
        MaxZ = maxZ;
    }

    public IReadOnlyList<SoundSourceDefinition> SoundSources => _soundSources;

    public IReadOnlyDictionary<long, Chunk> Chunks => _chunks;

    public Chunk GetChunk(long chunkKey) => _chunks.TryGetValue(chunkKey, out var chunk) ? chunk : Chunk.EmptyChunk;

    private Chunk GetOrCreateChunk(long chunkKey)
    {
        ref Chunk? chunk = ref CollectionsMarshal.GetValueRefOrAddDefault(_chunks, chunkKey, out _);
        return chunk ??= new Chunk();
    }

    public TerrainType GetTile(int x, int y, int z)
    {
        var (localX, localY, localZ) = MapHelpers.WorldToLocal(x, y, z);
        return GetChunk(MapHelpers.WorldToChunkKey(x, y, z)).GetTile(localX, localY, localZ);
    }

    /// <summary>True if the block at (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>) stops a body. Movement and spawning both ask this, so they can't disagree about what blocks.</summary>
    public bool IsSolid(int x, int y, int z) => GetTile(x, y, z).IsSolid();

    public void SetTile(int x, int y, int z, TerrainType tile)
    {
        var (localX, localY, localZ) = MapHelpers.WorldToLocal(x, y, z);
        GetOrCreateChunk(MapHelpers.WorldToChunkKey(x, y, z)).SetTile(localX, localY, localZ, tile);
    }

    /// <summary>Fills a box with one kind of block. Each row of X is cut where it crosses a chunk border, so every piece is one contiguous run of a chunk's array, filled in one go.</summary>
    public void SetTiles(CoordinateRange range, TerrainType tile)
    {
        for (int z = range.MinZ; z <= range.MaxZ; z++)
        {
            for (int y = range.MinY; y <= range.MaxY; y++)
            {
                for (int x = range.MinX; x <= range.MaxX;)
                {
                    int length = Math.Min(range.MaxX - x + 1, MapHelpers.ChunkSize - (x & MapHelpers.ChunkMask));
                    var (localX, localY, localZ) = MapHelpers.WorldToLocal(x, y, z);
                    GetOrCreateChunk(MapHelpers.WorldToChunkKey(x, y, z)).FillRow(localX, localY, localZ, length, tile);
                    x += length;
                }
            }
        }
    }

    public void AddSoundSource(CoordinateRange bounds, string audioFile) => _soundSources.Add(new SoundSourceDefinition(bounds, audioFile));
}
