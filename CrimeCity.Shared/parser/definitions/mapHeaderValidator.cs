using Pidgin;
using static Pidgin.Parser;
using static Pidgin.Parser<char>;

namespace CrimeCity.Shared.MapParsing;

public static class HeaderValidator
{
    private static Parser<char, Action<MapHeader>> CreateUpdaterParser<T>(
        string propertyKey,
        Parser<char, T> valueParser,
        Action<MapHeader, T> updateAction)
    {
        return
        from _ in Lexer.Lexeme(String("map"))
        from propertyName in String(propertyKey).Before(SkipWhitespaces)
        from __ in Lexer.Equal
        from value in valueParser
        select new Action<MapHeader>(builder => updateAction(builder, value));
    }

    /// <summary>The "map name = ...", "map width = ...", "map length = ..." and "map height = ..." lines a map file opens with, in any order.</summary>
    public static Parser<char, MapHeader> MapData()
    {
        var anyMapPropertyUpdater =
        OneOf(
            Try(CreateUpdaterParser("name", Lexer.QuotedString, (builder, value) => builder.Name = value)),
            Try(CreateUpdaterParser("width", Lexer.Integer, (builder, value) => builder.Width = value)),
            Try(CreateUpdaterParser("length", Lexer.Integer, (builder, value) => builder.Length = value)),
            Try(CreateUpdaterParser("height", Lexer.Integer, (builder, value) => builder.Height = value)))
            .Before(SkipWhitespaces).Or(Fail<Action<MapHeader>>("fuck my life"));

        return anyMapPropertyUpdater.Many()
            .Select(listOfUpdateActions =>
            {
                var mapHeader = new MapHeader();
                foreach (var updateAction in listOfUpdateActions)
                    updateAction(mapHeader);
                return mapHeader;
            });
    }
}
