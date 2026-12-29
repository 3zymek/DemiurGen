namespace demiur;

internal sealed class DeclarationReader(TokenCursor cursor)
{
    public Dictionary<string, string> ReadArguments()
    {
        Dictionary<string, string> arguments = new(StringComparer.OrdinalIgnoreCase);
        cursor.Expect("(");

        while (!cursor.Is(")"))
        {
            Token name = cursor.Take();

            if (name.Type != TokenType.Identifier)
            {
                throw new SourceException("Expected annotation argument name", name);
            }

            string value = "true";

            if (cursor.Match("="))
            {
                var tokens = ReadExpression(",", ")");

                if (tokens.Count == 0)
                {
                    throw new SourceException("Expected annotation argument value", cursor.Current);
                }

                value = string.Concat(tokens.Select(token => token.Value));
            }

            if (!arguments.TryAdd(name.Value, value))
            {
                throw new SourceException($"Duplicate argument '{name.Value}'", name);
            }

            if (!cursor.Match(","))
            {
                break;
            }
        }

        cursor.Expect(")");
        return arguments;
    }

    public FieldInfo ReadField()
    {
        var arguments = ReadArguments();
        var declaration = cursor.ReadUntil(";", "=", "{", "}");
        var (type, name) = SplitDeclaration(declaration);

        if (!cursor.Is(";"))
        {
            ReadExpression(";", "}");
        }

        cursor.Expect(";");
        return new FieldInfo(type, name, arguments);
    }

    public FunctionInfo ReadFunction()
    {
        var arguments = ReadArguments();
        var signature = cursor.ReadUntil("(", ";", "}");
        var (returnType, name) = SplitDeclaration(signature);
        List<VariableDeclaration> parameters = [];

        cursor.Expect("(");

        while (!cursor.Is(")"))
        {
            var parameter = ReadExpression(",", ")");
            var defaultIndex = parameter.FindIndex(token => token.Value == "=");
            string? defaultValue = null;

            if (defaultIndex >= 0)
            {
                defaultValue = FormatTokens(parameter.Skip(defaultIndex + 1));
                parameter = parameter.Take(defaultIndex).ToList();
            }

            if (parameter.Count > 0 && !(parameter.Count == 1 && parameter[0].Value == "void"))
            {
                var (type, parameterName) = SplitDeclaration(parameter);

                parameters.Add(new VariableDeclaration
                {
                    Name = parameterName,
                    Type = type,
                    DefaultValue = defaultValue
                });
            }

            if (!cursor.Match(","))
            {
                break;
            }
        }

        cursor.Expect(")");
        return new FunctionInfo(returnType, name, parameters, arguments);
    }

    private List<Token> ReadExpression(params string[] terminators)
    {
        List<Token> result = [];
        Stack<string> closing = new();

        while (!cursor.AtEnd && !(closing.Count == 0 && terminators.Contains(cursor.Current.Value)))
        {
            Token token = cursor.Take();

            if (token.Value is "(" or "[" or "{" or "<")
            {
                closing.Push(token.Value switch
                {
                    "(" => ")",
                    "[" => "]",
                    "{" => "}",
                    _ => ">"
                });
            }
            else if (closing.Count > 0 && token.Value == closing.Peek())
            {
                closing.Pop();
            }

            result.Add(token);
        }

        return result;
    }

    private (string Type, string Name) SplitDeclaration(List<Token> tokens)
    {
        int nameIndex = tokens.FindLastIndex(token => token.Type == TokenType.Identifier);

        if (nameIndex < 1)
        {
            throw new SourceException("Expected a type followed by a name", cursor.Current);
        }

        string type = FormatTokens(tokens.Take(nameIndex));
        return (type, tokens[nameIndex].Value);
    }

    private static string FormatTokens(IEnumerable<Token> tokens)
    {
        string result = "";
        Token? previous = null;

        foreach (Token token in tokens)
        {
            if (previous?.Type == TokenType.Identifier && token.Type == TokenType.Identifier)
            {
                result += " ";
            }

            result += token.Value;
            previous = token;
        }

        return result;
    }
}
