namespace demiur;

internal sealed class Parser(SupportedMacros macros)
{
    public List<ClassInfo> Parse(List<Token> tokens)
    {
        TokenCursor cursor = new(tokens);
        DeclarationReader declarations = new(cursor);
        List<ClassInfo> classes = [];
        Stack<(string Name, int Depth)> namespaces = new();
        int depth = 0;

        while (!cursor.AtEnd)
        {
            if (cursor.Match("namespace"))
            {
                string name = string.Concat(cursor.ReadUntil("{", ";", "=").Select(token => token.Value));

                if (cursor.Match("{"))
                {
                    depth++;
                    namespaces.Push((name, depth));
                }

                continue;
            }

            if (cursor.Match(macros.ClassMacro))
            {
                string currentNamespace = string.Join("::",
                    namespaces.Reverse().Select(entry => entry.Name).Where(name => name.Length > 0));

                classes.Add(ReadClass(cursor, declarations, currentNamespace));
                continue;
            }

            if (cursor.Match("{"))
            {
                depth++;
                continue;
            }

            if (cursor.Match("}"))
            {
                if (namespaces.Count > 0 && namespaces.Peek().Depth == depth)
                {
                    namespaces.Pop();
                }

                depth = Math.Max(0, depth - 1);
                continue;
            }

            cursor.Take();
        }

        return classes;
    }

    private ClassInfo ReadClass(TokenCursor cursor, DeclarationReader declarations, string currentNamespace)
    {
        var arguments = declarations.ReadArguments();

        if (!cursor.Match("class") && !cursor.Match("struct"))
        {
            throw new SourceException("Expected class or struct after annotation", cursor.Current);
        }

        var names = cursor.ReadUntil(":", "{", ";");
        string? name = names.LastOrDefault(token => token.Type == TokenType.Identifier && token.Value != "final")?.Value;

        if (name == null)
        {
            throw new SourceException("Expected class name", cursor.Current);
        }

        cursor.ReadUntil("{", ";");
        cursor.Expect("{");

        List<FieldInfo> fields = [];
        List<FunctionInfo> functions = [];
        int depth = 1;

        while (!cursor.AtEnd && depth > 0)
        {
            if (cursor.Match("{"))
            {
                depth++;
                continue;
            }

            if (cursor.Match("}"))
            {
                depth--;
                continue;
            }

            if (depth == 1 && cursor.Match(macros.PropertyMacro))
            {
                fields.Add(declarations.ReadField());
                continue;
            }

            if (depth == 1 && cursor.Match(macros.FunctionMacro))
            {
                functions.Add(declarations.ReadFunction());
                continue;
            }

            cursor.Take();
        }

        if (depth != 0)
        {
            throw new SourceException("Unterminated class body", cursor.Current);
        }

        return new ClassInfo(name, currentNamespace, arguments, fields, functions);
    }
}
