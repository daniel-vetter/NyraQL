namespace DVetter.NyraQL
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
        public DocumentNode(IReadOnlyList<LetStatementNode> lets, ExpressionNode expression, TokenNode endOfFile)
        {
            Lets = lets;
            Expression = expression;
            EndOfFile = endOfFile;
        }

        public IReadOnlyList<LetStatementNode> Lets { get; }
        public ExpressionNode Expression { get; }
        public TokenNode EndOfFile { get; }
        public override IEnumerable<SyntaxNode> GetChildren() => [.. Lets, Expression, EndOfFile];
        public static DocumentNode CreateMissing(string? error = null) => new([], ExpressionNode.CreateMissing(), TokenNode.CreateMissing()) { Error = error };
    }

    public sealed class LetStatementNode : SyntaxNode
    {
        public LetStatementNode(TokenNode letKeyword, TokenNode name, TokenNode equalsToken, ExpressionNode expression, TokenNode semicolon)
        {
            LetKeyword = letKeyword;
            Name = name;
            EqualsToken = equalsToken;
            Expression = expression;
            Semicolon = semicolon;
        }

        public TokenNode LetKeyword { get; }
        public TokenNode Name { get; }
        public TokenNode EqualsToken { get; }
        public ExpressionNode Expression { get; }
        public TokenNode Semicolon { get; }
        public override IEnumerable<SyntaxNode> GetChildren() => [LetKeyword, Name, EqualsToken, Expression, Semicolon];
        public static LetStatementNode CreateMissing(string? error = null) => new(TokenNode.CreateMissing(), TokenNode.CreateMissing(), TokenNode.CreateMissing(), ExpressionNode.CreateMissing(), TokenNode.CreateMissing()) { Error = error };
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

    public sealed class TimeSpanLiteralExpressionNode(TokenNode token) : LiteralExpressionNode(token)
    {
        public static new TimeSpanLiteralExpressionNode CreateMissing(string? error = null) => new(TokenNode.CreateMissing()) { Error = error };
    }

    public sealed class BoolLiteralExpressionNode(TokenNode token) : LiteralExpressionNode(token)
    {
        public bool Value => Token.Text == "true";
        public static new BoolLiteralExpressionNode CreateMissing(string? error = null) => new(TokenNode.CreateMissing()) { Error = error };
    }

    public sealed class NullLiteralExpressionNode(TokenNode token) : LiteralExpressionNode(token)
    {
        public static new NullLiteralExpressionNode CreateMissing(string? error = null) => new(TokenNode.CreateMissing()) { Error = error };
    }

    public sealed class InExpressionNode : ExpressionNode
    {
        public InExpressionNode(ExpressionNode left, TokenNode operatorToken, TokenNode openParen, ExpressionListNode values, TokenNode closeParen)
        {
            Left = left;
            OperatorToken = operatorToken;
            OpenParen = openParen;
            Values = values;
            CloseParen = closeParen;
        }

        public ExpressionNode Left { get; }
        public TokenNode OperatorToken { get; }
        public TokenNode OpenParen { get; }
        public ExpressionListNode Values { get; }
        public TokenNode CloseParen { get; }
        public bool IsNegated => OperatorToken.Text == "!in";
        public override IEnumerable<SyntaxNode> GetChildren() => [Left, OperatorToken, OpenParen, Values, CloseParen];
        public static new InExpressionNode CreateMissing(string? error = null) => new(ExpressionNode.CreateMissing(), TokenNode.CreateMissing(), TokenNode.CreateMissing(), ExpressionListNode.CreateMissing(), TokenNode.CreateMissing()) { Error = error };
    }

    public sealed class ExpressionListNode : SyntaxNode
    {
        public ExpressionListNode(IReadOnlyList<ExpressionNode> expressions, IReadOnlyList<TokenNode> commas)
        {
            Expressions = expressions;
            Commas = commas;
        }

        public IReadOnlyList<ExpressionNode> Expressions { get; }
        public IReadOnlyList<TokenNode> Commas { get; }
        public override IEnumerable<SyntaxNode> GetChildren()
        {
            for (var i = 0; i < Expressions.Count; i++)
            {
                yield return Expressions[i];
                if (i < Commas.Count)
                    yield return Commas[i];
            }
        }
        public static ExpressionListNode CreateMissing(string? error = null) => new([], []) { Error = error };
    }

    public sealed class DateTimeLiteralExpressionNode : ExpressionNode
    {
        public DateTimeLiteralExpressionNode(TokenNode keyword, TokenNode openParen, TokenNode value, TokenNode closeParen)
        {
            Keyword = keyword;
            OpenParen = openParen;
            Value = value;
            CloseParen = closeParen;
        }

        public TokenNode Keyword { get; }
        public TokenNode OpenParen { get; }
        public TokenNode Value { get; }
        public TokenNode CloseParen { get; }
        public override IEnumerable<SyntaxNode> GetChildren() => [Keyword, OpenParen, Value, CloseParen];
        public static new DateTimeLiteralExpressionNode CreateMissing(string? error = null) => new(TokenNode.CreateMissing(), TokenNode.CreateMissing(), TokenNode.CreateMissing(), TokenNode.CreateMissing()) { Error = error };
    }

    public sealed class ParameterReferenceNode : ExpressionNode
    {
        public ParameterReferenceNode(TokenNode token)
        {
            Token = token;
        }

        public TokenNode Token { get; }
        public string Name => Token.Text.TrimStart('@');
        public override IEnumerable<SyntaxNode> GetChildren() => [Token];
        public static new ParameterReferenceNode CreateMissing(string? error = null) => new(TokenNode.CreateMissing()) { Error = error };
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

    public sealed class ModuloExpressionNode(ExpressionNode left, TokenNode operatorToken, ExpressionNode right) : BinaryExpressionNode(left, operatorToken, right)
    {
        public static new ModuloExpressionNode CreateMissing(string? error = null) => new(ExpressionNode.CreateMissing(), TokenNode.CreateMissing(), ExpressionNode.CreateMissing()) { Error = error };
    }

    public sealed class EqualsExpressionNode(ExpressionNode left, TokenNode operatorToken, ExpressionNode right) : BinaryExpressionNode(left, operatorToken, right)
    {
        public static new EqualsExpressionNode CreateMissing(string? error = null) => new(ExpressionNode.CreateMissing(), TokenNode.CreateMissing(), ExpressionNode.CreateMissing()) { Error = error };
    }

    public sealed class NotEqualsExpressionNode(ExpressionNode left, TokenNode operatorToken, ExpressionNode right) : BinaryExpressionNode(left, operatorToken, right)
    {
        public static new NotEqualsExpressionNode CreateMissing(string? error = null) => new(ExpressionNode.CreateMissing(), TokenNode.CreateMissing(), ExpressionNode.CreateMissing()) { Error = error };
    }

    public sealed class LessThanExpressionNode(ExpressionNode left, TokenNode operatorToken, ExpressionNode right) : BinaryExpressionNode(left, operatorToken, right)
    {
        public static new LessThanExpressionNode CreateMissing(string? error = null) => new(ExpressionNode.CreateMissing(), TokenNode.CreateMissing(), ExpressionNode.CreateMissing()) { Error = error };
    }

    public sealed class LessThanOrEqualExpressionNode(ExpressionNode left, TokenNode operatorToken, ExpressionNode right) : BinaryExpressionNode(left, operatorToken, right)
    {
        public static new LessThanOrEqualExpressionNode CreateMissing(string? error = null) => new(ExpressionNode.CreateMissing(), TokenNode.CreateMissing(), ExpressionNode.CreateMissing()) { Error = error };
    }

    public sealed class GreaterThanExpressionNode(ExpressionNode left, TokenNode operatorToken, ExpressionNode right) : BinaryExpressionNode(left, operatorToken, right)
    {
        public static new GreaterThanExpressionNode CreateMissing(string? error = null) => new(ExpressionNode.CreateMissing(), TokenNode.CreateMissing(), ExpressionNode.CreateMissing()) { Error = error };
    }

    public sealed class GreaterThanOrEqualExpressionNode(ExpressionNode left, TokenNode operatorToken, ExpressionNode right) : BinaryExpressionNode(left, operatorToken, right)
    {
        public static new GreaterThanOrEqualExpressionNode CreateMissing(string? error = null) => new(ExpressionNode.CreateMissing(), TokenNode.CreateMissing(), ExpressionNode.CreateMissing()) { Error = error };
    }

    public sealed class CaseInsensitiveEqualsExpressionNode(ExpressionNode left, TokenNode operatorToken, ExpressionNode right) : BinaryExpressionNode(left, operatorToken, right)
    {
        public static new CaseInsensitiveEqualsExpressionNode CreateMissing(string? error = null) => new(ExpressionNode.CreateMissing(), TokenNode.CreateMissing(), ExpressionNode.CreateMissing()) { Error = error };
    }

    public sealed class CaseInsensitiveNotEqualsExpressionNode(ExpressionNode left, TokenNode operatorToken, ExpressionNode right) : BinaryExpressionNode(left, operatorToken, right)
    {
        public static new CaseInsensitiveNotEqualsExpressionNode CreateMissing(string? error = null) => new(ExpressionNode.CreateMissing(), TokenNode.CreateMissing(), ExpressionNode.CreateMissing()) { Error = error };
    }

    public sealed class ContainsExpressionNode(ExpressionNode left, TokenNode operatorToken, ExpressionNode right) : BinaryExpressionNode(left, operatorToken, right)
    {
        public static new ContainsExpressionNode CreateMissing(string? error = null) => new(ExpressionNode.CreateMissing(), TokenNode.CreateMissing(), ExpressionNode.CreateMissing()) { Error = error };
    }

    public sealed class StartsWithExpressionNode(ExpressionNode left, TokenNode operatorToken, ExpressionNode right) : BinaryExpressionNode(left, operatorToken, right)
    {
        public static new StartsWithExpressionNode CreateMissing(string? error = null) => new(ExpressionNode.CreateMissing(), TokenNode.CreateMissing(), ExpressionNode.CreateMissing()) { Error = error };
    }

    public sealed class EndsWithExpressionNode(ExpressionNode left, TokenNode operatorToken, ExpressionNode right) : BinaryExpressionNode(left, operatorToken, right)
    {
        public static new EndsWithExpressionNode CreateMissing(string? error = null) => new(ExpressionNode.CreateMissing(), TokenNode.CreateMissing(), ExpressionNode.CreateMissing()) { Error = error };
    }

    public sealed class NotContainsExpressionNode(ExpressionNode left, TokenNode operatorToken, ExpressionNode right) : BinaryExpressionNode(left, operatorToken, right)
    {
        public static new NotContainsExpressionNode CreateMissing(string? error = null) => new(ExpressionNode.CreateMissing(), TokenNode.CreateMissing(), ExpressionNode.CreateMissing()) { Error = error };
    }

    public sealed class NotStartsWithExpressionNode(ExpressionNode left, TokenNode operatorToken, ExpressionNode right) : BinaryExpressionNode(left, operatorToken, right)
    {
        public static new NotStartsWithExpressionNode CreateMissing(string? error = null) => new(ExpressionNode.CreateMissing(), TokenNode.CreateMissing(), ExpressionNode.CreateMissing()) { Error = error };
    }

    public sealed class NotEndsWithExpressionNode(ExpressionNode left, TokenNode operatorToken, ExpressionNode right) : BinaryExpressionNode(left, operatorToken, right)
    {
        public static new NotEndsWithExpressionNode CreateMissing(string? error = null) => new(ExpressionNode.CreateMissing(), TokenNode.CreateMissing(), ExpressionNode.CreateMissing()) { Error = error };
    }

    public sealed class AndExpressionNode(ExpressionNode left, TokenNode operatorToken, ExpressionNode right) : BinaryExpressionNode(left, operatorToken, right)
    {
        public static new AndExpressionNode CreateMissing(string? error = null) => new(ExpressionNode.CreateMissing(), TokenNode.CreateMissing(), ExpressionNode.CreateMissing()) { Error = error };
    }

    public sealed class OrExpressionNode(ExpressionNode left, TokenNode operatorToken, ExpressionNode right) : BinaryExpressionNode(left, operatorToken, right)
    {
        public static new OrExpressionNode CreateMissing(string? error = null) => new(ExpressionNode.CreateMissing(), TokenNode.CreateMissing(), ExpressionNode.CreateMissing()) { Error = error };
    }

    public sealed class NotExpressionNode : ExpressionNode
    {
        public NotExpressionNode(TokenNode notKeyword, ExpressionNode operand)
        {
            NotKeyword = notKeyword;
            Operand = operand;
        }

        public TokenNode NotKeyword { get; }
        public ExpressionNode Operand { get; }
        public override IEnumerable<SyntaxNode> GetChildren() => [NotKeyword, Operand];
        public static new NotExpressionNode CreateMissing(string? error = null) => new(TokenNode.CreateMissing(), ExpressionNode.CreateMissing()) { Error = error };
    }

    public sealed class NegateExpressionNode : ExpressionNode
    {
        public NegateExpressionNode(TokenNode minusToken, ExpressionNode operand)
        {
            MinusToken = minusToken;
            Operand = operand;
        }

        public TokenNode MinusToken { get; }
        public ExpressionNode Operand { get; }
        public override IEnumerable<SyntaxNode> GetChildren() => [MinusToken, Operand];
        public static new NegateExpressionNode CreateMissing(string? error = null) => new(TokenNode.CreateMissing(), ExpressionNode.CreateMissing()) { Error = error };
    }

    public sealed class PipeExpressionNode : ExpressionNode
    {
        public PipeExpressionNode(ExpressionNode source, TokenNode pipe, QueryOperatorNode queryOperator)
        {
            Source = source;
            Pipe = pipe;
            QueryOperator = queryOperator;
        }

        public ExpressionNode Source { get; }
        public TokenNode Pipe { get; }
        public QueryOperatorNode QueryOperator { get; }
        public override IEnumerable<SyntaxNode> GetChildren() => [Source, Pipe, QueryOperator];
        public static new PipeExpressionNode CreateMissing(string? error = null) => new(ExpressionNode.CreateMissing(), TokenNode.CreateMissing(), QueryOperatorNode.CreateMissing()) { Error = error };
    }

    public closed class QueryOperatorNode : SyntaxNode
    {
        public static QueryOperatorNode CreateMissing(string? error = null) => MissingQueryOperatorNode.CreateMissing(error);
    }

    public sealed class MissingQueryOperatorNode : QueryOperatorNode
    {
        public override IEnumerable<SyntaxNode> GetChildren() => [];
        public static new MissingQueryOperatorNode CreateMissing(string? error = null) => new() { Error = error };
    }

    public sealed class WhereOperatorNode : QueryOperatorNode
    {
        public WhereOperatorNode(TokenNode whereKeyword, ExpressionNode condition)
        {
            WhereKeyword = whereKeyword;
            Condition = condition;
        }

        public TokenNode WhereKeyword { get; }
        public ExpressionNode Condition { get; }
        public override IEnumerable<SyntaxNode> GetChildren() => [WhereKeyword, Condition];
        public static new WhereOperatorNode CreateMissing(string? error = null) => new(TokenNode.CreateMissing(), ExpressionNode.CreateMissing()) { Error = error };
    }

    public sealed class ProjectOperatorNode : QueryOperatorNode
    {
        public ProjectOperatorNode(TokenNode projectKeyword, ProjectionListNode projections)
        {
            ProjectKeyword = projectKeyword;
            Projections = projections;
        }

        public TokenNode ProjectKeyword { get; }
        public ProjectionListNode Projections { get; }
        public override IEnumerable<SyntaxNode> GetChildren() => [ProjectKeyword, Projections];
        public static new ProjectOperatorNode CreateMissing(string? error = null) => new(TokenNode.CreateMissing(), ProjectionListNode.CreateMissing()) { Error = error };
    }

    public sealed class ExtendOperatorNode : QueryOperatorNode
    {
        public ExtendOperatorNode(TokenNode extendKeyword, ProjectionListNode projections)
        {
            ExtendKeyword = extendKeyword;
            Projections = projections;
        }

        public TokenNode ExtendKeyword { get; }
        public ProjectionListNode Projections { get; }
        public override IEnumerable<SyntaxNode> GetChildren() => [ExtendKeyword, Projections];
        public static new ExtendOperatorNode CreateMissing(string? error = null) => new(TokenNode.CreateMissing(), ProjectionListNode.CreateMissing()) { Error = error };
    }

    public sealed class SortOperatorNode : QueryOperatorNode
    {
        public SortOperatorNode(TokenNode sortKeyword, TokenNode byKeyword, SortKeyListNode keys)
        {
            SortKeyword = sortKeyword;
            ByKeyword = byKeyword;
            Keys = keys;
        }

        public TokenNode SortKeyword { get; }
        public TokenNode ByKeyword { get; }
        public SortKeyListNode Keys { get; }
        public override IEnumerable<SyntaxNode> GetChildren() => [SortKeyword, ByKeyword, Keys];
        public static new SortOperatorNode CreateMissing(string? error = null) => new(TokenNode.CreateMissing(), TokenNode.CreateMissing(), SortKeyListNode.CreateMissing()) { Error = error };
    }

    public sealed class SortKeyListNode : SyntaxNode
    {
        public SortKeyListNode(IReadOnlyList<SortKeyNode> keys, IReadOnlyList<TokenNode> commas)
        {
            Keys = keys;
            Commas = commas;
        }

        public IReadOnlyList<SortKeyNode> Keys { get; }
        public IReadOnlyList<TokenNode> Commas { get; }
        public override IEnumerable<SyntaxNode> GetChildren()
        {
            for (var i = 0; i < Keys.Count; i++)
            {
                yield return Keys[i];
                if (i < Commas.Count)
                    yield return Commas[i];
            }
        }
        public static SortKeyListNode CreateMissing(string? error = null) => new([], []) { Error = error };
    }

    public sealed class SortKeyNode : SyntaxNode
    {
        public SortKeyNode(ExpressionNode expression, TokenNode? direction)
        {
            Expression = expression;
            Direction = direction;
        }

        public ExpressionNode Expression { get; }
        public TokenNode? Direction { get; }
        public bool IsDescending => Direction?.Text == "desc";
        public override IEnumerable<SyntaxNode> GetChildren() => Direction == null ? [Expression] : [Expression, Direction];
        public static SortKeyNode CreateMissing(string? error = null) => new(ExpressionNode.CreateMissing(), null) { Error = error };
    }

    public sealed class TakeOperatorNode : QueryOperatorNode
    {
        public TakeOperatorNode(TokenNode takeKeyword, ExpressionNode count)
        {
            TakeKeyword = takeKeyword;
            Count = count;
        }

        public TokenNode TakeKeyword { get; }
        public ExpressionNode Count { get; }
        public override IEnumerable<SyntaxNode> GetChildren() => [TakeKeyword, Count];
        public static new TakeOperatorNode CreateMissing(string? error = null) => new(TokenNode.CreateMissing(), ExpressionNode.CreateMissing()) { Error = error };
    }

    public sealed class ProjectAwayOperatorNode : QueryOperatorNode
    {
        public ProjectAwayOperatorNode(TokenNode keyword, ExpressionListNode columns)
        {
            Keyword = keyword;
            Columns = columns;
        }

        public TokenNode Keyword { get; }
        public ExpressionListNode Columns { get; }
        public override IEnumerable<SyntaxNode> GetChildren() => [Keyword, Columns];
        public static new ProjectAwayOperatorNode CreateMissing(string? error = null) => new(TokenNode.CreateMissing(), ExpressionListNode.CreateMissing()) { Error = error };
    }

    public sealed class ProjectRenameOperatorNode : QueryOperatorNode
    {
        public ProjectRenameOperatorNode(TokenNode keyword, ProjectionListNode renames)
        {
            Keyword = keyword;
            Renames = renames;
        }

        public TokenNode Keyword { get; }
        public ProjectionListNode Renames { get; }
        public override IEnumerable<SyntaxNode> GetChildren() => [Keyword, Renames];
        public static new ProjectRenameOperatorNode CreateMissing(string? error = null) => new(TokenNode.CreateMissing(), ProjectionListNode.CreateMissing()) { Error = error };
    }

    public sealed class UnionOperatorNode : QueryOperatorNode
    {
        public UnionOperatorNode(TokenNode unionKeyword, ExpressionNode right)
        {
            UnionKeyword = unionKeyword;
            Right = right;
        }

        public TokenNode UnionKeyword { get; }
        public ExpressionNode Right { get; }
        public override IEnumerable<SyntaxNode> GetChildren() => [UnionKeyword, Right];
        public static new UnionOperatorNode CreateMissing(string? error = null) => new(TokenNode.CreateMissing(), ExpressionNode.CreateMissing()) { Error = error };
    }

    public sealed class DistinctOperatorNode : QueryOperatorNode
    {
        public DistinctOperatorNode(TokenNode distinctKeyword, ProjectionListNode columns)
        {
            DistinctKeyword = distinctKeyword;
            Columns = columns;
        }

        public TokenNode DistinctKeyword { get; }
        public ProjectionListNode Columns { get; }
        public override IEnumerable<SyntaxNode> GetChildren() => [DistinctKeyword, Columns];
        public static new DistinctOperatorNode CreateMissing(string? error = null) => new(TokenNode.CreateMissing(), ProjectionListNode.CreateMissing()) { Error = error };
    }

    public sealed class TopOperatorNode : QueryOperatorNode
    {
        public TopOperatorNode(TokenNode topKeyword, ExpressionNode count, TokenNode byKeyword, SortKeyListNode keys)
        {
            TopKeyword = topKeyword;
            Count = count;
            ByKeyword = byKeyword;
            Keys = keys;
        }

        public TokenNode TopKeyword { get; }
        public ExpressionNode Count { get; }
        public TokenNode ByKeyword { get; }
        public SortKeyListNode Keys { get; }
        public override IEnumerable<SyntaxNode> GetChildren() => [TopKeyword, Count, ByKeyword, Keys];
        public static new TopOperatorNode CreateMissing(string? error = null) => new(TokenNode.CreateMissing(), ExpressionNode.CreateMissing(), TokenNode.CreateMissing(), SortKeyListNode.CreateMissing()) { Error = error };
    }

    public sealed class CountOperatorNode : QueryOperatorNode
    {
        public CountOperatorNode(TokenNode countKeyword)
        {
            CountKeyword = countKeyword;
        }

        public TokenNode CountKeyword { get; }
        public override IEnumerable<SyntaxNode> GetChildren() => [CountKeyword];
        public static new CountOperatorNode CreateMissing(string? error = null) => new(TokenNode.CreateMissing()) { Error = error };
    }

    public sealed class JoinOperatorNode : QueryOperatorNode
    {
        public JoinOperatorNode(TokenNode joinKeyword, TokenNode? kind, ExpressionNode right, TokenNode onKeyword, JoinConditionListNode conditions)
        {
            JoinKeyword = joinKeyword;
            Kind = kind;
            Right = right;
            OnKeyword = onKeyword;
            Conditions = conditions;
        }

        public TokenNode JoinKeyword { get; }
        public TokenNode? Kind { get; }
        public ExpressionNode Right { get; }
        public TokenNode OnKeyword { get; }
        public JoinConditionListNode Conditions { get; }
        public bool IsLeftJoin => Kind?.Text == "left";
        public override IEnumerable<SyntaxNode> GetChildren() => Kind == null
            ? [JoinKeyword, Right, OnKeyword, Conditions]
            : [JoinKeyword, Kind, Right, OnKeyword, Conditions];
        public static new JoinOperatorNode CreateMissing(string? error = null) => new(TokenNode.CreateMissing(), null, ExpressionNode.CreateMissing(), TokenNode.CreateMissing(), JoinConditionListNode.CreateMissing()) { Error = error };
    }

    public sealed class JoinConditionListNode : SyntaxNode
    {
        public JoinConditionListNode(IReadOnlyList<JoinConditionNode> conditions, IReadOnlyList<TokenNode> commas)
        {
            Conditions = conditions;
            Commas = commas;
        }

        public IReadOnlyList<JoinConditionNode> Conditions { get; }
        public IReadOnlyList<TokenNode> Commas { get; }
        public override IEnumerable<SyntaxNode> GetChildren()
        {
            for (var i = 0; i < Conditions.Count; i++)
            {
                yield return Conditions[i];
                if (i < Commas.Count)
                    yield return Commas[i];
            }
        }
        public static JoinConditionListNode CreateMissing(string? error = null) => new([], []) { Error = error };
    }

    public sealed class JoinConditionNode : SyntaxNode
    {
        public JoinConditionNode(TokenNode left, TokenNode? equalsToken, TokenNode? right)
        {
            Left = left;
            EqualsToken = equalsToken;
            Right = right;
        }

        public TokenNode Left { get; }
        public TokenNode? EqualsToken { get; }
        public TokenNode? Right { get; }
        public TokenNode RightColumn => Right ?? Left;
        public override IEnumerable<SyntaxNode> GetChildren() => EqualsToken == null || Right == null ? [Left] : [Left, EqualsToken, Right];
        public static JoinConditionNode CreateMissing(string? error = null) => new(TokenNode.CreateMissing(), null, null) { Error = error };
    }

    public sealed class SummarizeOperatorNode : QueryOperatorNode
    {
        public SummarizeOperatorNode(TokenNode summarizeKeyword, ProjectionListNode aggregations, TokenNode? byKeyword, ProjectionListNode? groups)
        {
            SummarizeKeyword = summarizeKeyword;
            Aggregations = aggregations;
            ByKeyword = byKeyword;
            Groups = groups;
        }

        public TokenNode SummarizeKeyword { get; }
        public ProjectionListNode Aggregations { get; }
        public TokenNode? ByKeyword { get; }
        public ProjectionListNode? Groups { get; }
        public override IEnumerable<SyntaxNode> GetChildren() => ByKeyword == null || Groups == null
            ? [SummarizeKeyword, Aggregations]
            : [SummarizeKeyword, Aggregations, ByKeyword, Groups];
        public static new SummarizeOperatorNode CreateMissing(string? error = null) => new(TokenNode.CreateMissing(), ProjectionListNode.CreateMissing(), null, null) { Error = error };
    }

    public sealed class ProjectionListNode : SyntaxNode
    {
        public ProjectionListNode(IReadOnlyList<ProjectionNode> projections, IReadOnlyList<TokenNode> commas)
        {
            Projections = projections;
            Commas = commas;
        }

        public IReadOnlyList<ProjectionNode> Projections { get; }
        public IReadOnlyList<TokenNode> Commas { get; }
        public override IEnumerable<SyntaxNode> GetChildren()
        {
            for (var i = 0; i < Projections.Count; i++)
            {
                yield return Projections[i];
                if (i < Commas.Count)
                    yield return Commas[i];
            }
        }
        public static ProjectionListNode CreateMissing(string? error = null) => new([], []) { Error = error };
    }

    public closed class ProjectionNode : SyntaxNode
    {
        public static ProjectionNode CreateMissing(string? error = null) => ExpressionProjectionNode.CreateMissing(error);
    }

    public sealed class ExpressionProjectionNode : ProjectionNode
    {
        public ExpressionProjectionNode(ExpressionNode expression)
        {
            Expression = expression;
        }

        public ExpressionNode Expression { get; }
        public override IEnumerable<SyntaxNode> GetChildren() => [Expression];
        public static new ExpressionProjectionNode CreateMissing(string? error = null) => new(ExpressionNode.CreateMissing()) { Error = error };
    }

    public sealed class NamedProjectionNode : ProjectionNode
    {
        public NamedProjectionNode(TokenNode name, TokenNode equals, ExpressionNode expression)
        {
            Name = name;
            EqualsToken = equals;
            Expression = expression;
        }

        public TokenNode Name { get; }
        public TokenNode EqualsToken { get; }
        public ExpressionNode Expression { get; }
        public override IEnumerable<SyntaxNode> GetChildren() => [Name, EqualsToken, Expression];
        public static new NamedProjectionNode CreateMissing(string? error = null) => new(TokenNode.CreateMissing(), TokenNode.CreateMissing(), ExpressionNode.CreateMissing()) { Error = error };
    }

    public sealed class FunctionCallOperatorNode : QueryOperatorNode
    {
        public FunctionCallOperatorNode(FunctionCallExpressionNode call)
        {
            Call = call;
        }

        public FunctionCallExpressionNode Call { get; }
        public override IEnumerable<SyntaxNode> GetChildren() => [Call];
        public static new FunctionCallOperatorNode CreateMissing(string? error = null) => new(FunctionCallExpressionNode.CreateMissing()) { Error = error };
    }

    public sealed class FunctionCallExpressionNode : ExpressionNode
    {
        public FunctionCallExpressionNode(TokenNode name, TokenNode openParen, ArgumentListNode arguments, TokenNode closeParen)
        {
            Name = name;
            OpenParen = openParen;
            Arguments = arguments;
            CloseParen = closeParen;
        }

        public TokenNode Name { get; }
        public TokenNode OpenParen { get; }
        public ArgumentListNode Arguments { get; }
        public TokenNode CloseParen { get; }
        public override IEnumerable<SyntaxNode> GetChildren() => [Name, OpenParen, Arguments, CloseParen];
        public static new FunctionCallExpressionNode CreateMissing(string? error = null) => new(TokenNode.CreateMissing(), TokenNode.CreateMissing(), ArgumentListNode.CreateMissing(), TokenNode.CreateMissing()) { Error = error };
    }

    public sealed class ArgumentListNode : SyntaxNode
    {
        public ArgumentListNode(IReadOnlyList<ArgumentNode> arguments, IReadOnlyList<TokenNode> commas)
        {
            Arguments = arguments;
            Commas = commas;
        }

        public IReadOnlyList<ArgumentNode> Arguments { get; }
        public IReadOnlyList<TokenNode> Commas { get; }
        public override IEnumerable<SyntaxNode> GetChildren()
        {
            for (var i = 0; i < Arguments.Count; i++)
            {
                yield return Arguments[i];
                if (i < Commas.Count)
                    yield return Commas[i];
            }
        }
        public static ArgumentListNode CreateMissing(string? error = null) => new([], []) { Error = error };
    }

    public sealed class ArgumentNode : SyntaxNode
    {
        public ArgumentNode(TokenNode name, TokenNode colon, ExpressionNode value)
        {
            Name = name;
            Colon = colon;
            Value = value;
        }

        public TokenNode Name { get; }
        public TokenNode Colon { get; }
        public ExpressionNode Value { get; }
        public override IEnumerable<SyntaxNode> GetChildren() => [Name, Colon, Value];
        public static ArgumentNode CreateMissing(string? error = null) => new(TokenNode.CreateMissing(), TokenNode.CreateMissing(), ExpressionNode.CreateMissing()) { Error = error };
    }
}
