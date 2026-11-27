namespace CrimeCity.Shared.Maps;

public enum TerrainType : ushort
{
    Air,
    Concrete,
    Concrete2,
    Stone,
    Grass
}

public static class TerrainRules
{
    /// <summary>True if a body can't pass through this block. Every block but Air is solid: bodies stand on top of it and walk around it, and the type only says what it's made of, which decides how footsteps on it sound.</summary>
    public static bool IsSolid(this TerrainType tile) => tile != TerrainType.Air;
}

public class TerrainDefinition
{
    public readonly string Name;
    public readonly bool IsSolid;
    public readonly byte MaximumHp;

    public TerrainDefinition(string name, bool isSolid, byte maxHp)
    {
        Name = name;
        IsSolid = isSolid;
        MaximumHp = maxHp;
    }
}

public static class TerrainRegistry
{
    private static Dictionary<TerrainType, TerrainDefinition> _terrainDefinitions;
    static TerrainRegistry()
    {
        _terrainDefinitions = new()
        {
            {TerrainType.Concrete, new TerrainDefinition(name: "Concrete", isSolid: true, maxHp: 255) }
        };
    }

    public static TerrainDefinition? GetTerrainById(TerrainType tileID)
    {
        _terrainDefinitions.TryGetValue(tileID, out var terrain);
        return terrain;
    }
}