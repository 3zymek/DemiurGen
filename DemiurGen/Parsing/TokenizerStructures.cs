namespace demiur;

internal enum TokenType
{
    Identifier,
    Number,
    String,
    Symbol,
    End
}

internal sealed record Token(TokenType Type, string Value, int Line, string File);

internal sealed class SourceException(string message, Token token)
    : Exception($"{token.File}:{token.Line}: {message}");
