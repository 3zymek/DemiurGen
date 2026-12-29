namespace demiur;

internal sealed class TokenCursor(IReadOnlyList<Token> tokens)
{
    private int position;

    public Token Current => tokens[Math.Min(position, tokens.Count - 1)];
    public bool AtEnd => Current.Type == TokenType.End;

    public bool Is(string value) => Current.Value == value;

    public Token Take()
    {
        Token token = Current;

        if (!AtEnd)
        {
            position++;
        }

        return token;
    }

    public bool Match(string value)
    {
        if (!Is(value))
        {
            return false;
        }

        Take();
        return true;
    }

    public Token Expect(string value)
    {
        if (!Is(value))
        {
            throw new SourceException($"Expected '{value}', got '{Current.Value}'", Current);
        }

        return Take();
    }

    public List<Token> ReadUntil(params string[] terminators)
    {
        List<Token> result = [];

        while (!AtEnd && !terminators.Contains(Current.Value))
        {
            result.Add(Take());
        }

        return result;
    }
}
