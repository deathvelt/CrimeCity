using System.Numerics;
using CrimeCity.Shared.Data;

namespace CrimeCity.Shared.Maps;

/// <summary>Finds where a character can start on a map. This stands in for authored spawn points in the map format, which could also account for things geometry can't express.</summary>
public static class SpawnPoint
{
    /// <summary>
    /// Searches rings of columns ever farther from the middle of the map, and in each column climbs from the bottom, for the first spot where a character stands on solid ground with open space for its whole body. The spot is the middle of a block, so a footprint smaller than a block sits on one block instead of straddling a boundary.
    /// A map with nowhere to stand gets its middle, at the top, and the character falls.
    /// </summary>
    public static Vector3 Find(Map map)
    {
        int centreX = (map.MinX + map.MaxX) / 2, centreY = (map.MinY + map.MaxY) / 2;
        int reach = Math.Max(map.MaxX - map.MinX, map.MaxY - map.MinY);
        for (int ring = 0; ring <= reach; ring++)
        {
            for (int dy = -ring; dy <= ring; dy++)
            {
                for (int dx = -ring; dx <= ring; dx++)
                {
                    // Only the ring's own edge; everything inside it was tried by a smaller ring.
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != ring)
                        continue;
                    for (int z = map.MinZ + 1; z <= map.MaxZ; z++)
                    {
                        var spot = new Vector3(centreX + dx + 0.5f, centreY + dy + 0.5f, z);
                        if (Fits(map, spot))
                            return spot;
                    }
                }
            }
        }

        return new Vector3(centreX + 0.5f, centreY + 0.5f, map.MaxZ);
    }

    /// <summary>True if a character standing at <paramref name="feet"/> would have solid ground under its whole footprint and nothing solid where its body is.</summary>
    public static bool Fits(Map map, Vector3 feet)
    {
        const float epsilon = 0.001f;
        Vector3 size = EntityTemplate.CharacterSize;
        int left = (int)MathF.Floor(feet.X - size.X / 2f + epsilon), right = (int)MathF.Floor(feet.X + size.X / 2f - epsilon);
        int south = (int)MathF.Floor(feet.Y - size.Y / 2f + epsilon), north = (int)MathF.Floor(feet.Y + size.Y / 2f - epsilon);
        int floor = (int)MathF.Floor(feet.Z - epsilon), bottom = (int)MathF.Floor(feet.Z + epsilon), top = (int)MathF.Floor(feet.Z + size.Z - epsilon);

        for (int y = south; y <= north; y++)
        {
            for (int x = left; x <= right; x++)
            {
                if (!map.IsSolid(x, y, floor))
                    return false;
                for (int z = bottom; z <= top; z++)
                {
                    if (map.IsSolid(x, y, z))
                        return false;
                }
            }
        }
        return true;
    }
}
