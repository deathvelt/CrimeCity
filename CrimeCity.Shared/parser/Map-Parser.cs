using System.Text;
using CrimeCity.Shared.Logging;
using Pidgin;
using static Pidgin.Parser<char>;

namespace CrimeCity.Shared.MapParsing;

public class MapParser
{
    private readonly Dictionary<string, Parser<char, IElementSchema>> _parsers;
    private readonly Parser<char, IElementSchema?> _dispatcher;
    public MapParser()
    {
        _parsers = new()
        {
            { "tile", Parsers.Tile.Select(result => (IElementSchema)result)},
            { "sound_source", Parsers.SoundSource.Select(result => (IElementSchema)result) },
        };
        _dispatcher = Lexer.Identifier.Bind(keyword =>
        {
            if (_parsers.TryGetValue(keyword, out Parser<char, IElementSchema>? parser))
            {
                return parser.Select(res => (IElementSchema?)res);
            }
            GameLog.World.Warn($"Skipped a map line with the unknown keyword '{keyword}'.");
            return Lexer.SkipLine.Then(Return<IElementSchema?>(null));
        });
    }

    public MapData ParseFile(string filepath)
    {
        string lines = File.ReadAllText(filepath, Encoding.UTF8);
        var fullParser =
        from header in HeaderValidator.MapData()
        from body in _dispatcher.Until(End)
        select new MapData(header, body.OfType<IElementSchema>().ToList());
        return fullParser.ParseOrThrow(lines);
    }
}