using System.Text;

namespace demiur;

internal sealed class Tokenizer(ParserConfig config)
{
    public List<Token> Tokenize(string source, string file)
    {
        return new Scanner(source, file, config).Scan();
    }

    private sealed class Scanner(string source, string file, ParserConfig config)
    {
        private readonly List<Token> tokens = [];
        private int position;
        private int line = 1;

        public List<Token> Scan()
        {
            while (position < source.Length)
            {
                int start = position;
                int startLine = line;
                char current = Advance();

                if (char.IsWhiteSpace(current))
                {
                    continue;
                }

                if (current == '#' && IsDirectiveStart(start))
                {
                    SkipDirective();
                    continue;
                }

                if (current == '/' && Peek() == '/')
                {
                    SkipLineComment();
                    continue;
                }

                if (current == '/' && Peek() == '*')
                {
                    SkipBlockComment(startLine);
                    continue;
                }

                if (current == 'R' && Peek() == '"')
                {
                    ReadRawString(startLine);
                    continue;
                }

                if (current is '"' or '\'')
                {
                    ReadQuotedLiteral(current, startLine);
                    continue;
                }

                if (char.IsLetter(current) || current == '_')
                {
                    ReadIdentifier(start, startLine);
                    continue;
                }

                if (char.IsDigit(current) || (current == '.' && char.IsDigit(Peek())))
                {
                    ReadNumber(start, startLine);
                    continue;
                }

                if (current == ':' && Peek() == ':')
                {
                    Advance();
                }

                Add(TokenType.Symbol, source[start..position], startLine);
            }

            Add(TokenType.End, "", line);
            return tokens;
        }

        private char Peek(int offset = 0)
        {
            int index = position + offset;
            return index < source.Length ? source[index] : '\0';
        }

        private char Advance()
        {
            char current = source[position++];

            if (current == '\n')
            {
                line++;
            }

            return current;
        }

        private void Add(TokenType type, string value, int startLine)
        {
            tokens.Add(new Token(type, value, startLine, file));
        }

        private SourceException Error(string message, int startLine)
        {
            return new SourceException(message, new Token(TokenType.Symbol, "", startLine, file));
        }

        private bool IsDirectiveStart(int start)
        {
            int lineStart = start == 0 ? 0 : source.LastIndexOf('\n', start - 1) + 1;
            return source.AsSpan(lineStart, start - lineStart).Trim().IsEmpty;
        }

        private void SkipDirective()
        {
            while (position < source.Length)
            {
                if (Advance() != '\n')
                {
                    continue;
                }

                int previous = position - 2;
                if (previous >= 0 && source[previous] == '\r')
                {
                    previous--;
                }

                if (previous < 0 || source[previous] != '\\')
                {
                    return;
                }
            }
        }

        private void SkipLineComment()
        {
            while (position < source.Length && Peek() != '\n')
            {
                Advance();
            }
        }

        private void SkipBlockComment(int startLine)
        {
            Advance();

            while (position < source.Length && !(Peek() == '*' && Peek(1) == '/'))
            {
                Advance();
            }

            if (position == source.Length)
            {
                throw Error("Unterminated comment", startLine);
            }

            Advance();
            Advance();
        }

        private void ReadQuotedLiteral(char quote, int startLine)
        {
            StringBuilder value = new();

            while (position < source.Length && Peek() != quote)
            {
                char current = Advance();

                if (current == '\\' && position < source.Length)
                {
                    char escaped = Advance();
                    value.Append(escaped switch
                    {
                        'n' => '\n',
                        'r' => '\r',
                        't' => '\t',
                        _ => escaped
                    });
                }
                else
                {
                    value.Append(current);
                }
            }

            if (position == source.Length)
            {
                throw Error("Unterminated literal", startLine);
            }

            Advance();
            Add(TokenType.String, value.ToString(), startLine);
        }

        private void ReadRawString(int startLine)
        {
            Advance();
            int delimiterStart = position;

            while (position < source.Length && Peek() != '(' && position - delimiterStart <= 16)
            {
                Advance();
            }

            if (position == source.Length || Peek() != '(')
            {
                throw Error("Invalid raw string", startLine);
            }

            string delimiter = source[delimiterStart..position];
            Advance();

            int valueStart = position;
            int end = source.IndexOf(")" + delimiter + "\"", position, StringComparison.Ordinal);

            if (end < 0)
            {
                throw Error("Unterminated raw string", startLine);
            }

            string value = source[valueStart..end];

            while (position < end + delimiter.Length + 2)
            {
                Advance();
            }

            Add(TokenType.String, value, startLine);
        }

        private void ReadIdentifier(int start, int startLine)
        {
            while (char.IsLetterOrDigit(Peek()) || Peek() == '_')
            {
                Advance();
            }

            string identifier = source[start..position];
            bool ignored = config.TokensToIgnore.Contains(identifier)
                || config.EndsWithToIgnore.Any(suffix => identifier.EndsWith(suffix, StringComparison.Ordinal))
                || config.StartsWithToIgnore.Any(prefix => identifier.StartsWith(prefix, StringComparison.Ordinal));

            if (!ignored)
            {
                Add(TokenType.Identifier, identifier, startLine);
            }
        }

        private void ReadNumber(int start, int startLine)
        {
            while (char.IsLetterOrDigit(Peek()) || Peek() is '.' or '_'
                || (Peek() is '+' or '-' && position > start && source[position - 1] is 'e' or 'E'))
            {
                Advance();
            }

            Add(TokenType.Number, source[start..position], startLine);
        }
    }
}
