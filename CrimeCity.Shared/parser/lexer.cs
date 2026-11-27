using System.Text.Json;
using Pidgin;
using static Pidgin.Parser;
using static Pidgin.Parser<char>;

namespace CrimeCity.Shared.MapParsing;

public static class Lexer
{
    public static Parser<char, T> Lexeme<T>(Parser<char, T> p) => p.Before(SkipWhitespaces);
    public static readonly Parser<char, string> Identifier = Lexeme(Token(c => !char.IsWhiteSpace(c)).AtLeastOnceString());
    public static readonly Parser<char, int> Integer = Lexeme(Num);
    public static readonly Parser<char, float> Float = Lexeme(Real.Select(f => (float)f));
    public static readonly Parser<char, char> Equal = Lexeme(Char('=').Between(SkipWhitespaces));
    public static readonly Parser<char, string> QuotedString = Lexeme<string>(
        AnyCharExcept('\"').ManyString().Between(Char('\"'))
    );
    public static readonly Parser<char, Unit> SkipLine =
        Any.Until(EndOfLine).Then(EndOfLine.Optional()).ThenReturn(Unit.Value);

    private static readonly Parser<char, string> JsonObjectString =
        Rec<char, string>(jsonObj =>
            from openBrace in Char('{')
            from content in (
                // OPTION 1: A full, nested JSON object. This returns a string.
                jsonObj
                // OPTION 2: A single character that is NOT a brace.
                // We convert the char to a string so the types match Option 1.
                .Or(Token(c => c != '{' && c != '}').Select(c => c.ToString()))
            )
            .Many() // Apply this rule many times...
            .Select(string.Concat) // ...and join all the resulting strings together.
            from closeBrace in Char('}')
                // Finally, rebuild the full string including the outer braces.
            select openBrace + content + closeBrace
        );


    // Read with JsonDocument rather than the reflection-based serializer, which native AOT can't compile ahead of time. Each value is the JsonElement the serializer would have produced for an object-typed value anyway, cloned so it outlives the document.
    public static readonly Parser<char, Dictionary<string, object>> JsonObject =
        Lexeme(JsonObjectString)
            .Select(s =>
            {
                using JsonDocument document = JsonDocument.Parse(s);
                return document.RootElement.EnumerateObject().ToDictionary(property => property.Name, property => (object)property.Value.Clone());
            });
}