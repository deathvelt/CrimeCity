using Pidgin;
using CrimeCity.Shared.Maps;
using static Pidgin.Parser;

namespace CrimeCity.Shared.MapParsing;

public static class ParserHelpers
{
    public static Parser<char, T> Argument<T>(string name, Parser<char, T> valueParser)
    {
        var namedArgument =
            from parsedName in Lexer.Identifier.Assert(n => n.Equals(name, StringComparison.OrdinalIgnoreCase))
            from eq in Lexer.Equal
            from val in valueParser
            select val;
        return Try(namedArgument).Or(valueParser);
    }

    /// <summary>A box of blocks as six whole numbers: the lowest and highest X, then Y, then Z, each pair inclusive.</summary>
    public static Parser<char, CoordinateRange> Coordinates()
    {
        return from minX in Lexer.Integer
               from maxX in Lexer.Integer
               from minY in Lexer.Integer
               from maxY in Lexer.Integer
               from minZ in Lexer.Integer
               from maxZ in Lexer.Integer
               select new CoordinateRange(minX, maxX, minY, maxY, minZ, maxZ);
    }
}