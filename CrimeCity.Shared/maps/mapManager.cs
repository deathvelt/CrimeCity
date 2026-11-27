using CrimeCity.Shared.Logging;
using CrimeCity.Shared.Maps;

namespace CrimeCity.Shared.Managers;

/// <summary>
/// Can create, get, and delete maps. Stores all preexisting maps.
/// </summary>
public sealed class MapManager
{
    /// <summary>The map every manager starts with, and the one to fall back on when a named map doesn't exist.</summary>
    public const string InitialMapName = "initial";

    private readonly Dictionary<string, Map> _maps = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, Map>.ValueCollection Maps => _maps.Values;

    public MapManager()
    {
        // A plain concrete floor at the bottom, with the space above it open, so there's always somewhere to stand.
        var initialMap = CreateMap(InitialMapName, 0, 100, 0, 100, 0, 15);
        initialMap.SetTiles(new CoordinateRange(0, 100, 0, 100, 0, 0), TerrainType.Concrete);
    }

    public Map CreateMap(string name, int minX, int maxX, int minY, int maxY, int minZ, int maxZ)
    {
        var newMap = new Map(name, minX, maxX, minY, maxY, minZ, maxZ);
        _maps.Add(name, newMap);
        GameLog.World.Info($"New map: {name}");
        return newMap;
    }

    public Map? GetMap(string name)
    {
        _maps.TryGetValue(name, out Map? res);
        return res;
    }

    /// <summary>The named map, or the initial map with a warning if it doesn't exist. Throws if the initial map is gone too, since nothing can be placed without a map.</summary>
    public Map Resolve(string name)
    {
        if (GetMap(name) is Map map)
            return map;

        GameLog.World.Warn($"Map '{name}' doesn't exist; using '{InitialMapName}' instead.");
        return GetMap(InitialMapName)
            ?? throw new InvalidOperationException($"Neither map '{name}' nor the fallback '{InitialMapName}' exists.");
    }
}
