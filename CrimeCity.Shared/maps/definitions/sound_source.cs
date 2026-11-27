namespace CrimeCity.Shared.Maps;

/// <summary>A sound that fills a box of the map, such as traffic along a street, played on a loop for as long as the map is.</summary>
public sealed record SoundSourceDefinition(CoordinateRange Bounds, string AudioPath);
