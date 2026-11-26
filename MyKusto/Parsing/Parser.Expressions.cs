using System.Diagnostics.CodeAnalysis;

namespace MyKusto
{
    public partial class Parser
    {
        private delegate BinaryExpressionNode BinaryFactory(ExpressionNode left, TokenNode operatorToken, ExpressionNode right);

        private static readonly (string Text, int Precedence, BinaryFactory Create)[] BinaryOperators =
        [
            ("*", 2, (l, op, r) => new MultiplyExpressionNode(l, op, r)),
            ("/", 2, (l, op, r) => new DivideExpressionNode(l, op, r)),
            ("+", 1, (l, op, r) => new AddExpressionNode(l, op, r)),
            ("-", 1, (l, op, r) => new SubtractExpressionNode(l, op, r)),
        ];

        private bool TryParseExpression([NotNullWhen(true)] out ExpressionNode? expression, int parentPrecedence = 0)
        {
            if (!TryParsePrimaryExpression(out expression))
                return false;

            while (TryParseBinaryOperator(parentPrecedence, out var op, out var operatorToken))
            {
                if (!TryParseExpression(out var right, op.Precedence))
                    right = ExpressionNode.CreateMissing($"Expression expected after '{operatorToken.Text}'");
                expression = op.Create(expression, operatorToken, right);
            }

            return true;
        }

        private bool TryParseBinaryOperator(int parentPrecedence, out (string Text, int Precedence, BinaryFactory Create) op, [NotNullWhen(true)] out TokenNode? token)
        {
            foreach (var candidate in BinaryOperators)
            {
                if (candidate.Precedence > parentPrecedence && TryParseToken(candidate.Text, out token))
                {
                    op = candidate;
                    return true;
                }
            }

            op = default;
            token = null;
            return false;
        }

        private bool TryParsePrimaryExpression([NotNullWhen(true)] out ExpressionNode? expression)
        {
            if (TryParseNumber(out var number))
            {
                expression = new NumberLiteralExpressionNode(number);
                return true;
            }

            if (TryParseString(out var text))
            {
                expression = new StringLiteralExpressionNode(text);
                return true;
            }

            if (TryParseIdentifier(out var identifier))
            {
                expression = new NameReferenceNode(identifier);
                return true;
            }

            if (TryParseToken("(", out var openParen))
            {
                if (!TryParseExpression(out var inner))
                    inner = ExpressionNode.CreateMissing("Expression expected");
                var closeParen = ParseExpectedToken(")", "')' expected");
                expression = new ParenthesizedExpressionNode(openParen, inner, closeParen);
                return true;
            }

            expression = null;
            return false;
        }
    }
}
