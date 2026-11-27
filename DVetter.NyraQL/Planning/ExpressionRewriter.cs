namespace DVetter.NyraQL
{
    public static class ExpressionRewriter
    {
        public static ExpressionNode ReplaceColumns(ExpressionNode expression, IReadOnlyDictionary<string, ExpressionNode> replacements) =>
            Replace(expression, node => node is NameReferenceNode name && replacements.TryGetValue(name.Identifier.Text, out var replacement) ? Wrap(replacement) : null);

        public static ExpressionNode Replace(ExpressionNode expression, Func<ExpressionNode, ExpressionNode?> replace)
        {
            if (replace(expression) is { } replaced)
                return replaced;

            ExpressionNode Rewrite(ExpressionNode node) => Replace(node, replace);

            return expression switch
            {
                NameReferenceNode or ParameterReferenceNode or LiteralExpressionNode or DateTimeLiteralExpressionNode or MissingExpressionNode or PipeExpressionNode => expression,
                ParenthesizedExpressionNode { Expression: PipeExpressionNode } => expression,
                ParenthesizedExpressionNode parenthesized => new ParenthesizedExpressionNode(parenthesized.OpenParen, Rewrite(parenthesized.Expression), parenthesized.CloseParen),
                NotExpressionNode not => new NotExpressionNode(not.NotKeyword, Rewrite(not.Operand)),
                NegateExpressionNode negate => new NegateExpressionNode(negate.MinusToken, Rewrite(negate.Operand)),
                InExpressionNode @in => new InExpressionNode(Rewrite(@in.Left), @in.OperatorToken, @in.OpenParen, new ExpressionListNode(@in.Values.Expressions.Select(Rewrite).ToList(), @in.Values.Commas), @in.CloseParen),
                FunctionCallExpressionNode call => new FunctionCallExpressionNode(call.Name, call.OpenParen,
                    new ArgumentListNode(
                        call.Arguments.Arguments.Select(a => new ArgumentNode(a.Name, a.Colon, Rewrite(a.Value))).ToList(),
                        call.Arguments.Commas),
                    call.CloseParen),
                BinaryExpressionNode binary => RewriteBinary(binary, Rewrite(binary.Left), Rewrite(binary.Right)),
            };
        }

        public static ExpressionNode Wrap(ExpressionNode replacement) => replacement switch
        {
            NameReferenceNode or LiteralExpressionNode or DateTimeLiteralExpressionNode or ParenthesizedExpressionNode or FunctionCallExpressionNode => replacement,
            _ => new ParenthesizedExpressionNode(new TokenNode("", "("), replacement, new TokenNode("", ")")),
        };

        private static BinaryExpressionNode RewriteBinary(BinaryExpressionNode binary, ExpressionNode left, ExpressionNode right)
        {
            var op = binary.OperatorToken;
            return binary switch
            {
                AddExpressionNode => new AddExpressionNode(left, op, right),
                SubtractExpressionNode => new SubtractExpressionNode(left, op, right),
                MultiplyExpressionNode => new MultiplyExpressionNode(left, op, right),
                DivideExpressionNode => new DivideExpressionNode(left, op, right),
                ModuloExpressionNode => new ModuloExpressionNode(left, op, right),
                EqualsExpressionNode => new EqualsExpressionNode(left, op, right),
                NotEqualsExpressionNode => new NotEqualsExpressionNode(left, op, right),
                LessThanExpressionNode => new LessThanExpressionNode(left, op, right),
                LessThanOrEqualExpressionNode => new LessThanOrEqualExpressionNode(left, op, right),
                GreaterThanExpressionNode => new GreaterThanExpressionNode(left, op, right),
                GreaterThanOrEqualExpressionNode => new GreaterThanOrEqualExpressionNode(left, op, right),
                CaseInsensitiveEqualsExpressionNode => new CaseInsensitiveEqualsExpressionNode(left, op, right),
                CaseInsensitiveNotEqualsExpressionNode => new CaseInsensitiveNotEqualsExpressionNode(left, op, right),
                ContainsExpressionNode => new ContainsExpressionNode(left, op, right),
                StartsWithExpressionNode => new StartsWithExpressionNode(left, op, right),
                EndsWithExpressionNode => new EndsWithExpressionNode(left, op, right),
                NotContainsExpressionNode => new NotContainsExpressionNode(left, op, right),
                NotStartsWithExpressionNode => new NotStartsWithExpressionNode(left, op, right),
                NotEndsWithExpressionNode => new NotEndsWithExpressionNode(left, op, right),
                AndExpressionNode => new AndExpressionNode(left, op, right),
                OrExpressionNode => new OrExpressionNode(left, op, right),
            };
        }
    }
}
