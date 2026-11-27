using System.Diagnostics.CodeAnalysis;

namespace DVetter.NyraQL
{
    public partial class Parser
    {
        private bool TryParseToken(string text, [NotNullWhen(true)] out TokenNode? token)
        {
            return TryParseToken(() =>
            {
                for (var i = 0; i < text.Length; i++)
                    if (_reader.Peek(i) != text[i])
                        return false;
                _reader.Position += text.Length;
                return true;
            }, out token);
        }

        private bool TryParseNumber([NotNullWhen(true)] out TokenNode? token)
        {
            return TryParseToken(() =>
            {
                if (!SkipWhile(char.IsDigit))
                    return false;
                if (_reader.Peek() == '.' && char.IsDigit(_reader.Peek(1)))
                {
                    _reader.Read();
                    SkipWhile(char.IsDigit);
                }
                return true;
            }, out token);
        }

        private bool TryParseTimeSpan([NotNullWhen(true)] out TokenNode? token)
        {
            return TryParseToken(() =>
            {
                if (!SkipWhile(char.IsDigit))
                    return false;
                if (_reader.Peek() == '.' && char.IsDigit(_reader.Peek(1)))
                {
                    _reader.Read();
                    SkipWhile(char.IsDigit);
                }

                var unitStart = _reader.Position;
                if (!SkipWhile(char.IsLetter) || SkipWhile(IsIdentifierPart))
                    return false;
                return Literals.TimeSpanUnits.ContainsKey(_reader.Substring(unitStart));
            }, out token);
        }

        private bool TryParseParameter([NotNullWhen(true)] out TokenNode? token)
        {
            var named = true;
            var success = TryParseToken(() =>
            {
                if (_reader.Peek() != '@')
                    return false;
                _reader.Read();
                named = IsIdentifierStart(_reader.Peek()) && SkipWhile(IsIdentifierPart);
                return true;
            }, out token);

            if (success && !named)
                token = new TokenNode(token!.LeadingTrivia, token.Text) { Error = "Parameter name expected after '@'" };
            return success;
        }

        private bool TryParseDateTimeValue([NotNullWhen(true)] out TokenNode? token)
        {
            return TryParseToken(() =>
            {
                var start = _reader.Position;
                SkipWhile(c => c != ')' && !IsLineBreak(c));
                var length = _reader.Substring(start).TrimEnd().Length;
                _reader.Position = start + length;
                return length > 0;
            }, out token);
        }

        private bool TryParseString([NotNullWhen(true)] out TokenNode? token)
        {
            var terminated = false;
            var success = TryParseToken(() =>
            {
                var quote = _reader.Peek();
                if (quote != '"' && quote != '\'')
                    return false;

                _reader.Read();
                while (!_reader.IsAtEnd && !IsLineBreak(_reader.Peek()))
                {
                    var c = _reader.Read();
                    if (c == quote)
                    {
                        terminated = true;
                        break;
                    }
                    if (c == '\\' && !_reader.IsAtEnd && !IsLineBreak(_reader.Peek()))
                        _reader.Read();
                }
                return true;
            }, out token);

            if (success && !terminated)
                token = new TokenNode(token!.LeadingTrivia, token.Text) { Error = "Unterminated string" };
            return success;
        }

        private bool TryParseIdentifier([NotNullWhen(true)] out TokenNode? token)
        {
            return TryParseToken(() => IsIdentifierStart(_reader.Peek()) && SkipWhile(IsIdentifierPart), out token);
        }

        private bool TryParseEndOfFile([NotNullWhen(true)] out TokenNode? token)
        {
            return TryParseToken(() => _reader.IsAtEnd, out token);
        }

        private bool TryParseKeyword(string keyword, [NotNullWhen(true)] out TokenNode? token)
        {
            return TryParseToken(() =>
            {
                var start = _reader.Position;
                return IsIdentifierStart(_reader.Peek()) && SkipWhile(IsIdentifierPart) && _reader.Substring(start) == keyword;
            }, out token);
        }

        private TokenNode ParseExpectedToken(string text, string error)
        {
            return TryParseTokenSkipping(text, out var token, "(", "|", ";") ? token : TokenNode.CreateMissing(error);
        }

        private bool TryParseTokenSkipping(string text, [NotNullWhen(true)] out TokenNode? token, params string[] stopAt)
        {
            if (TryParseToken(text, out token))
                return true;

            var start = _reader.Position;
            var skipped = new List<TokenNode>();
            while (!IsAtStopToken(stopAt))
            {
                skipped.Add(ParseUnexpectedToken());
                if (TryParseToken(text, out token))
                {
                    token = WithSkippedBefore(token, skipped);
                    return true;
                }
            }

            _reader.Position = start;
            token = null;
            return false;
        }

        private bool IsAtStopToken(string[] stopAt)
        {
            var start = _reader.Position;
            var result = TryParseEndOfFile(out _) || stopAt.Any(s => TryParseToken(s, out _));
            _reader.Position = start;
            return result;
        }

        private TokenNode ParseUnexpectedToken()
        {
            var token = ParseAnyToken();
            return new TokenNode(token.LeadingTrivia, token.Text) { Error = "Unexpected token" };
        }

        private static TokenNode WithSkippedBefore(TokenNode token, IReadOnlyList<TokenNode> skipped)
        {
            return skipped.Count == 0 ? token : new TokenNode(token.LeadingTrivia, token.Text) { Error = token.Error, SkippedBefore = skipped };
        }

        private TokenNode ParseAnyToken()
        {
            if (TryParseNumber(out var token) || TryParseString(out token) || TryParseIdentifier(out token))
                return token;

            var trivia = ParseTrivia();
            var start = _reader.Position;
            _reader.Read();
            return new TokenNode(trivia, _reader.Substring(start));
        }

        private bool TryParseToken(Func<bool> parseText, [NotNullWhen(true)] out TokenNode? token)
        {
            var start = _reader.Position;
            var trivia = ParseTrivia();
            var textStart = _reader.Position;

            if (!parseText())
            {
                _reader.Position = start;
                token = null;
                return false;
            }

            token = new TokenNode(trivia, _reader.Substring(textStart));
            return true;
        }

        private string ParseTrivia()
        {
            var start = _reader.Position;
            while (!_reader.IsAtEnd)
            {
                if (char.IsWhiteSpace(_reader.Peek()))
                    _reader.Read();
                else if (_reader.Peek() == '/' && _reader.Peek(1) == '/')
                    SkipWhile(c => !IsLineBreak(c));
                else
                    break;
            }
            return _reader.Substring(start);
        }

        private bool SkipWhile(Func<char, bool> predicate)
        {
            var start = _reader.Position;
            while (!_reader.IsAtEnd && predicate(_reader.Peek()))
                _reader.Read();
            return _reader.Position > start;
        }

        private static bool IsIdentifierStart(char c) => char.IsLetter(c) || c == '_';
        private static bool IsIdentifierPart(char c) => char.IsLetterOrDigit(c) || c == '_';
        private static bool IsLineBreak(char c) => c == '\n' || c == '\r';
    }
}
