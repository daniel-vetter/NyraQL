namespace MyKusto
{
    public closed class SyntaxNode
    {
        public string? Error { get; init; }
        public abstract IEnumerable<SyntaxNode> GetChildren();
    }

    public sealed class TokenNode : SyntaxNode
    {
        public TokenNode(string leadingTrivia, string text)
        {
            LeadingTrivia = leadingTrivia;
            Text = text;
        }

        public IReadOnlyList<TokenNode> SkippedBefore { get; init; } = [];
        public string LeadingTrivia { get; }
        public string Text { get; }
        public override IEnumerable<SyntaxNode> GetChildren() => SkippedBefore;
        public static TokenNode CreateMissing(string? error = null) => new("", "") { Error = error };
    }

    public sealed class DocumentNode : SyntaxNode
    {
        public DocumentNode(ExpressionNode expression, TokenNode endOfFile)
        {
            Expression = expression;
            EndOfFile = endOfFile;
        }

        public ExpressionNode Expression { get; }
        public TokenNode EndOfFile { get; }
        public override IEnumerable<SyntaxNode> GetChildren() => [Expression, EndOfFile];
        public static DocumentNode CreateMissing(string? error = null) => new(ExpressionNode.CreateMissing(), TokenNode.CreateMissing()) { Error = error };
    }

    public closed class ExpressionNode : SyntaxNode
    {
        public static ExpressionNode CreateMissing(string? error = null) => MissingExpressionNode.CreateMissing(error);
    }

    public sealed class MissingExpressionNode : ExpressionNode
    {
        public override IEnumerable<SyntaxNode> GetChildren() => [];
        public static new MissingExpressionNode CreateMissing(string? error = null) => new() { Error = error };
    }

    public closed class LiteralExpressionNode : ExpressionNode
    {
        protected LiteralExpressionNode(TokenNode token)
        {
            Token = token;
        }

        public TokenNode Token { get; }
        public override IEnumerable<SyntaxNode> GetChildren() => [Token];
    }

    public sealed class NumberLiteralExpressionNode(TokenNode token) : LiteralExpressionNode(token)
    {
        public static new NumberLiteralExpressionNode CreateMissing(string? error = null) => new(TokenNode.CreateMissing()) { Error = error };
    }

    public sealed class StringLiteralExpressionNode(TokenNode token) : LiteralExpressionNode(token)
    {
        public static new StringLiteralExpressionNode CreateMissing(string? error = null) => new(TokenNode.CreateMissing()) { Error = error };
    }

    public sealed class NameReferenceNode : ExpressionNode
    {
        public NameReferenceNode(TokenNode identifier)
        {
            Identifier = identifier;
        }

        public TokenNode Identifier { get; }
        public override IEnumerable<SyntaxNode> GetChildren() => [Identifier];
        public static new NameReferenceNode CreateMissing(string? error = null) => new(TokenNode.CreateMissing()) { Error = error };
    }

    public sealed class ParenthesizedExpressionNode : ExpressionNode
    {
        public ParenthesizedExpressionNode(TokenNode openParen, ExpressionNode expression, TokenNode closeParen)
        {
            OpenParen = openParen;
            Expression = expression;
            CloseParen = closeParen;
        }

        public TokenNode OpenParen { get; }
        public ExpressionNode Expression { get; }
        public TokenNode CloseParen { get; }
        public override IEnumerable<SyntaxNode> GetChildren() => [OpenParen, Expression, CloseParen];
        public static new ParenthesizedExpressionNode CreateMissing(string? error = null) => new(TokenNode.CreateMissing(), ExpressionNode.CreateMissing(), TokenNode.CreateMissing()) { Error = error };
    }

    public closed class BinaryExpressionNode : ExpressionNode
    {
        protected BinaryExpressionNode(ExpressionNode left, TokenNode operatorToken, ExpressionNode right)
        {
            Left = left;
            OperatorToken = operatorToken;
            Right = right;
        }

        public ExpressionNode Left { get; }
        public TokenNode OperatorToken { get; }
        public ExpressionNode Right { get; }
        public override IEnumerable<SyntaxNode> GetChildren() => [Left, OperatorToken, Right];
    }

    public sealed class AddExpressionNode(ExpressionNode left, TokenNode operatorToken, ExpressionNode right) : BinaryExpressionNode(left, operatorToken, right)
    {
        public static new AddExpressionNode CreateMissing(string? error = null) => new(ExpressionNode.CreateMissing(), TokenNode.CreateMissing(), ExpressionNode.CreateMissing()) { Error = error };
    }

    public sealed class SubtractExpressionNode(ExpressionNode left, TokenNode operatorToken, ExpressionNode right) : BinaryExpressionNode(left, operatorToken, right)
    {
        public static new SubtractExpressionNode CreateMissing(string? error = null) => new(ExpressionNode.CreateMissing(), TokenNode.CreateMissing(), ExpressionNode.CreateMissing()) { Error = error };
    }

    public sealed class MultiplyExpressionNode(ExpressionNode left, TokenNode operatorToken, ExpressionNode right) : BinaryExpressionNode(left, operatorToken, right)
    {
        public static new MultiplyExpressionNode CreateMissing(string? error = null) => new(ExpressionNode.CreateMissing(), TokenNode.CreateMissing(), ExpressionNode.CreateMissing()) { Error = error };
    }

    public sealed class DivideExpressionNode(ExpressionNode left, TokenNode operatorToken, ExpressionNode right) : BinaryExpressionNode(left, operatorToken, right)
    {
        public static new DivideExpressionNode CreateMissing(string? error = null) => new(ExpressionNode.CreateMissing(), TokenNode.CreateMissing(), ExpressionNode.CreateMissing()) { Error = error };
    }
}
