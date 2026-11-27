using CrimeCity.Shared.Maps;

namespace CrimeCity.Shared.Data;

public interface IMapElement;

public readonly record struct TileRange : IMapElement
{
    [CoordinateRangeTextBoxes]
    public readonly CoordinateRange Range;
    [ListBox("Tile type", typeof(TerrainType))]
    public readonly TerrainType Type;

    public TileRange(CoordinateRange range, TerrainType type)
    {
        Range = range;
        Type = type;
    }

    /// <summary>The range as a line of a map file.</summary>
    public static string SerializeText(CoordinateRange range, string tileName)
    {
        return $"tile {range.MinX} {range.MaxX} {range.MinY} {range.MaxY} {range.MinZ} {range.MaxZ} {tileName}";
    }
}
