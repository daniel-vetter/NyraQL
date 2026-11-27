using System.Diagnostics.CodeAnalysis;

namespace DVetter.NyraQL
{
    public partial class Parser
    {
        private delegate BinaryExpressionNode BinaryFactory(ExpressionNode left, TokenNode operatorToken, ExpressionNode right);

        private const int OrPrecedence = 1;
        private const int AndPrecedence = 2;
        private const int NotPrecedence = 3;
        private const int ComparisonPrecedence = 4;
        private const int AdditivePrecedence = 5;
        private const int MultiplicativePrecedence = 6;
        private const int UnaryPrecedence = 7;

        private static readonly (string Text, int Precedence, BinaryFactory Create)[] BinaryOperators =
        [
            ("*", MultiplicativePrecedence, (l, op, r) => new MultiplyExpressionNode(l, op, r)),
            ("/", MultiplicativePrecedence, (l, op, r) => new DivideExpressionNode(l, op, r)),
            ("%", MultiplicativePrecedence, (l, op, r) => new ModuloExpressionNode(l, op, r)),
            ("+", AdditivePrecedence, (l, op, r) => new AddExpressionNode(l, op, r)),
            ("-", AdditivePrecedence, (l, op, r) => new SubtractExpressionNode(l, op, r)),
            ("==", ComparisonPrecedence, (l, op, r) => new EqualsExpressionNode(l, op, r)),
            ("!=", ComparisonPrecedence, (l, op, r) => new NotEqualsExpressionNode(l, op, r)),
            ("=~", ComparisonPrecedence, (l, op, r) => new CaseInsensitiveEqualsExpressionNode(l, op, r)),
            ("!~", ComparisonPrecedence, (l, op, r) => new CaseInsensitiveNotEqualsExpressionNode(l, op, r)),
            ("<=", ComparisonPrecedence, (l, op, r) => new LessThanOrEqualExpressionNode(l, op, r)),
            (">=", ComparisonPrecedence, (l, op, r) => new GreaterThanOrEqualExpressionNode(l, op, r)),
            ("<", ComparisonPrecedence, (l, op, r) => new LessThanExpressionNode(l, op, r)),
            (">", ComparisonPrecedence, (l, op, r) => new GreaterThanExpressionNode(l, op, r)),
            ("contains", ComparisonPrecedence, (l, op, r) => new ContainsExpressionNode(l, op, r)),
            ("startswith", ComparisonPrecedence, (l, op, r) => new StartsWithExpressionNode(l, op, r)),
            ("endswith", ComparisonPrecedence, (l, op, r) => new EndsWithExpressionNode(l, op, r)),
            ("!contains", ComparisonPrecedence, (l, op, r) => new NotContainsExpressionNode(l, op, r)),
            ("!startswith", ComparisonPrecedence, (l, op, r) => new NotStartsWithExpressionNode(l, op, r)),
            ("!endswith", ComparisonPrecedence, (l, op, r) => new NotEndsWithExpressionNode(l, op, r)),
            ("and", AndPrecedence, (l, op, r) => new AndExpressionNode(l, op, r)),
            ("or", OrPrecedence, (l, op, r) => new OrExpressionNode(l, op, r)),
        ];

        private bool TryParseExpression([NotNullWhen(true)] out ExpressionNode? expression, int parentPrecedence = 0)
        {
            if (TryParseKeyword("not", out var notKeyword))
            {
                if (!TryParseExpression(out var operand, NotPrecedence))
                    operand = ExpressionNode.CreateMissing("Expression expected after 'not'");
                expression = new NotExpressionNode(notKeyword, operand);
            }
            else if (TryParseToken("-", out var minus))
            {
                if (!TryParseExpression(out var operand, UnaryPrecedence))
                    operand = ExpressionNode.CreateMissing("Expression expected after '-'");
                expression = new NegateExpressionNode(minus, operand);
            }
            else if (!TryParsePrimaryExpression(out expression))
            {
                return false;
            }

            while (true)
            {
                if (ComparisonPrecedence > parentPrecedence && TryParseInOperator(out var inToken))
                {
                    expression = ParseInExpression(expression, inToken);
                    continue;
                }

                if (!TryParseBinaryOperator(parentPrecedence, out var op, out var operatorToken))
                    break;
                if (!TryParseExpression(out var right, op.Precedence))
                    right = ExpressionNode.CreateMissing($"Expression expected after '{operatorToken.Text}'");
                expression = op.Create(expression, operatorToken, right);
            }

            return true;
        }

        private bool TryParseInOperator([NotNullWhen(true)] out TokenNode? token)
        {
            return TryParseKeyword("in", out token) || TryParseNegatedKeyword("in", out token);
        }

        private InExpressionNode ParseInExpression(ExpressionNode left, TokenNode operatorToken)
        {
            if (!TryParseToken("(", out var openParen))
            {
                openParen = TokenNode.CreateMissing($"'(' expected after '{operatorToken.Text}'");
                return new InExpressionNode(left, operatorToken, openParen, new ExpressionListNode([], []), TokenNode.CreateMissing());
            }

            var values = new List<ExpressionNode> { ParseInValue() };
            var commas = new List<TokenNode>();
            while (TryParseToken(",", out var comma))
            {
                commas.Add(comma);
                values.Add(ParseInValue());
            }

            var closeParen = ParseExpectedToken(")", "')' expected");
            return new InExpressionNode(left, operatorToken, openParen, new ExpressionListNode(values, commas), closeParen);
        }

        private ExpressionNode ParseInValue() =>
            TryParsePipeExpression(out var value) ? value : ExpressionNode.CreateMissing("Value expected");

        private bool TryParseBinaryOperator(int parentPrecedence, out (string Text, int Precedence, BinaryFactory Create) op, [NotNullWhen(true)] out TokenNode? token)
        {
            foreach (var candidate in BinaryOperators)
            {
                if (candidate.Precedence > parentPrecedence && TryParseOperatorToken(candidate.Text, out token))
                {
                    op = candidate;
                    return true;
                }
            }

            op = default;
            token = null;
            return false;
        }

        private bool TryParseOperatorToken(string text, [NotNullWhen(true)] out TokenNode? token)
        {
            if (text[0] == '!' && text.Length > 1 && IsIdentifierStart(text[1]))
                return TryParseNegatedKeyword(text[1..], out token);
            return IsIdentifierStart(text[0]) ? TryParseKeyword(text, out token) : TryParseToken(text, out token);
        }

        private bool TryParseNegatedKeyword(string keyword, [NotNullWhen(true)] out TokenNode? token)
        {
            return TryParseToken(() =>
            {
                if (_reader.Peek() != '!')
                    return false;
                _reader.Position++;
                var start = _reader.Position;
                return IsIdentifierStart(_reader.Peek()) && SkipWhile(IsIdentifierPart) && _reader.Substring(start) == keyword;
            }, out token);
        }

        private bool TryParsePrimaryExpression([NotNullWhen(true)] out ExpressionNode? expression)
        {
            if (TryParseTimeSpan(out var timeSpan))
            {
                if (!Literals.TryParseTimeSpan(timeSpan.Text, out _))
                    timeSpan = new TokenNode(timeSpan.LeadingTrivia, timeSpan.Text) { Error = "Time span is too large" };
                expression = new TimeSpanLiteralExpressionNode(timeSpan);
                return true;
            }

            if (TryParseDateTimeLiteral(out var dateTime))
            {
                expression = dateTime;
                return true;
            }

            if (TryParseNumber(out var number))
            {
                if (!Literals.IsValidNumber(number.Text))
                    number = new TokenNode(number.LeadingTrivia, number.Text) { Error = "Number is too large" };
                expression = new NumberLiteralExpressionNode(number);
                return true;
            }

            if (TryParseString(out var text))
            {
                expression = new StringLiteralExpressionNode(text);
                return true;
            }

            if (TryParseParameter(out var parameter))
            {
                expression = new ParameterReferenceNode(parameter);
                return true;
            }

            if (TryParseKeyword("true", out var literal) || TryParseKeyword("false", out literal))
            {
                expression = new BoolLiteralExpressionNode(literal);
                return true;
            }

            if (TryParseKeyword("null", out var nullKeyword))
            {
                expression = new NullLiteralExpressionNode(nullKeyword);
                return true;
            }

            if (TryParseFunctionCall(out var call))
            {
                expression = call;
                return true;
            }

            if (TryParseIdentifier(out var identifier))
            {
                expression = new NameReferenceNode(identifier);
                return true;
            }

            if (TryParseToken("(", out var openParen))
            {
                if (!TryParsePipeExpression(out var inner))
                    inner = ExpressionNode.CreateMissing("Expression expected");
                var closeParen = ParseExpectedToken(")", "')' expected");
                expression = new ParenthesizedExpressionNode(openParen, inner, closeParen);
                return true;
            }

            expression = null;
            return false;
        }

        private bool TryParseDateTimeLiteral([NotNullWhen(true)] out DateTimeLiteralExpressionNode? literal)
        {
            var start = _reader.Position;
            if (!TryParseKeyword("datetime", out var keyword) || !TryParseToken("(", out var openParen))
            {
                _reader.Position = start;
                literal = null;
                return false;
            }

            if (!TryParseDateTimeValue(out var value))
                value = TokenNode.CreateMissing("Date expected, e.g. 2026-01-31 or 2026-01-31 12:00:00");
            else if (Literals.ParseDateTime(value.Text) == null)
                value = new TokenNode(value.LeadingTrivia, value.Text) { Error = "Invalid date, expected e.g. 2026-01-31 or 2026-01-31 12:00:00" };

            var closeParen = ParseExpectedToken(")", "')' expected");
            literal = new DateTimeLiteralExpressionNode(keyword, openParen, value, closeParen);
            return true;
        }

        private bool TryParseFunctionCall([NotNullWhen(true)] out FunctionCallExpressionNode? call)
        {
            var start = _reader.Position;
            if (!TryParseIdentifier(out var name) || !TryParseToken("(", out var openParen))
            {
                _reader.Position = start;
                call = null;
                return false;
            }

            var arguments = ParseArgumentList();
            var closeParen = ParseExpectedToken(")", "')' expected");
            call = new FunctionCallExpressionNode(name, openParen, arguments, closeParen);
            return true;
        }

        private ArgumentListNode ParseArgumentList()
        {
            if (!TryParseArgument(out var first))
                return new ArgumentListNode([], []);

            var arguments = new List<ArgumentNode> { first };
            var commas = new List<TokenNode>();
            while (TryParseToken(",", out var comma))
            {
                commas.Add(comma);
                if (!TryParseArgument(out var argument))
                    argument = ArgumentNode.CreateMissing("Argument expected");
                arguments.Add(argument);
            }

            return new ArgumentListNode(arguments, commas);
        }

        private bool TryParseArgument([NotNullWhen(true)] out ArgumentNode? argument)
        {
            var start = _reader.Position;
            if (TryParseIdentifier(out var name) && TryParseToken(":", out var colon))
            {
                if (!TryParsePipeExpression(out var value))
                    value = ExpressionNode.CreateMissing($"Expression expected after '{name.Text}:'");
                argument = new ArgumentNode(name, colon, value);
                return true;
            }

            _reader.Position = start;
            if (TryParsePipeExpression(out var unnamed))
            {
                argument = new ArgumentNode(TokenNode.CreateMissing(), TokenNode.CreateMissing(), unnamed);
                return true;
            }

            argument = null;
            return false;
        }
    }
}
