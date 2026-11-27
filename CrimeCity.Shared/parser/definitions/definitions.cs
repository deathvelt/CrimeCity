using Pidgin;
using CrimeCity.Shared.Maps;

namespace CrimeCity.Shared.MapParsing;

public interface IElementSchema { }

/// <summary>The map's name and size in blocks: width east to west, length north to south, and height upward.</summary>
public sealed class MapHeader : IElementSchema
{
    public string Name = "";
    public int Width;
    public int Length;
    public int Height;
}

public readonly record struct MapData(MapHeader Header, IReadOnlyList<IElementSchema> Elements);

public readonly record struct SoundSourceData(CoordinateRange Coordinates, string Audio) : IElementSchema;

public readonly record struct TileData(CoordinateRange Coordinates, string Type) : IElementSchema;

public static class Parsers
{
    public static readonly Parser<char, TileData> Tile =
        from coordinates in ParserHelpers.Coordinates()
        from tile in Lexer.Identifier
        select new TileData(coordinates, tile);

    public static readonly Parser<char, SoundSourceData> SoundSource =
        from coordinates in ParserHelpers.Coordinates()
        from audio in ParserHelpers.Argument("audio", Lexer.Identifier)
        select new SoundSourceData(coordinates, audio);
}
