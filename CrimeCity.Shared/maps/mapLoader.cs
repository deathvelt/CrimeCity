using CrimeCity.Shared.Logging;
using CrimeCity.Shared.Managers;
using CrimeCity.Shared.MapParsing;
using Pidgin;

namespace CrimeCity.Shared.Maps;

/// <summary>Reads map files and builds the maps they describe in a <see cref="MapManager"/>.</summary>
public sealed class MapLoader(MapManager mapManager)
{
    /// <summary>The name of the folder the game keeps its map files in, beside the game itself. Relative paths are taken from the working directory, so the game passes the full path.</summary>
    public const string DefaultDirectory = "areas";

    private readonly MapParser _mapParser = new();

    /// <summary>Loads every .map file in <paramref name="directory"/>.</summary>
    /// <exception cref="InvalidDataException">A file doesn't parse; the message names it.</exception>
    public void LoadAll(string directory = DefaultDirectory)
    {
        string[] files = Directory.GetFiles(directory, "*.map");
        GameLog.World.Info($"Found {files.Length} maps in {directory}.");
        foreach (string file in files)
            Load(file);
    }

    /// <exception cref="InvalidDataException">The file doesn't parse; the message names it.</exception>
    public Map Load(string path)
    {
        MapData data;
        try
        {
            data = _mapParser.ParseFile(path);
        }
        catch (ParseException ex)
        {
            throw new InvalidDataException($"{Path.GetFileName(path)} isn't a valid map: {ex.Message}", ex);
        }
        return Build(data);
    }

    public Map Build(MapData data)
    {
        MapHeader header = data.Header;
        var map = mapManager.CreateMap(header.Name, 0, header.Width, 0, header.Length, 0, header.Height);
        foreach (var element in data.Elements)
        {
            switch (element)
            {
                case TileData tile:
                    if (!Enum.TryParse(tile.Type, ignoreCase: true, out TerrainType type))
                        throw new InvalidDataException($"Map {header.Name} uses the unknown block type '{tile.Type}'.");
                    map.SetTiles(tile.Coordinates, type);
                    break;
                case SoundSourceData soundSource:
                    map.AddSoundSource(soundSource.Coordinates, soundSource.Audio);
                    break;
            }
        }
        GameLog.World.Info($"Loaded map {header.Name}, {header.Width} by {header.Length} blocks and {header.Height} high.");
        return map;
    }
}
