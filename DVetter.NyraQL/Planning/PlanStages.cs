namespace DVetter.NyraQL
{
    public sealed record QueryPlan(LanguageModel Model, IReadOnlyList<PlanStage> Stages, IReadOnlyDictionary<ExpressionNode, QueryPlan>? Subqueries = null);

    public closed class PlanStage(IReadOnlyList<ColumnDefinition>? columns)
    {
        public IReadOnlyList<ColumnDefinition>? Columns { get; } = columns;
    }

    public sealed class ScanStage(TableDefinition table, IReadOnlyList<ColumnDefinition>? columns = null) : PlanStage(columns ?? table.Columns)
    {
        public TableDefinition Table { get; } = table;
    }

    public sealed class FilterStage(ExpressionNode condition, IReadOnlyList<ColumnDefinition>? columns) : PlanStage(columns)
    {
        public ExpressionNode Condition { get; } = condition;
    }

    public sealed class ProjectStage(IReadOnlyList<PlanColumn> projections, IReadOnlyList<ColumnDefinition>? columns) : PlanStage(columns)
    {
        public IReadOnlyList<PlanColumn> Projections { get; } = projections;
    }

    public sealed class ExtendStage(IReadOnlyList<PlanColumn> projections, IReadOnlyList<ColumnDefinition>? columns) : PlanStage(columns)
    {
        public IReadOnlyList<PlanColumn> Projections { get; } = projections;
    }

    public sealed class FunctionStage(FunctionDefinition function, FunctionCallExpressionNode call, DataType? outputType) : PlanStage((outputType as TableType)?.Columns)
    {
        public FunctionDefinition Function { get; } = function;
        public FunctionCallExpressionNode Call { get; } = call;
        public DataType? OutputType { get; } = outputType;
    }

    public sealed class EvaluateStage(ExpressionNode expression) : PlanStage(null)
    {
        public ExpressionNode Expression { get; } = expression;
    }

    public sealed class SortStage(IReadOnlyList<SortKey> keys, IReadOnlyList<ColumnDefinition>? columns) : PlanStage(columns)
    {
        public IReadOnlyList<SortKey> Keys { get; } = keys;
    }

    public sealed class TakeStage(long count, IReadOnlyList<ColumnDefinition>? columns, long offset = 0) : PlanStage(columns)
    {
        public long Count { get; } = count;
        public long Offset { get; } = offset;
    }

    public sealed class SummarizeStage(IReadOnlyList<PlanColumn> groups, IReadOnlyList<PlanColumn> aggregations, IReadOnlyList<ColumnDefinition>? columns) : PlanStage(columns)
    {
        public IReadOnlyList<PlanColumn> Groups { get; } = groups;
        public IReadOnlyList<PlanColumn> Aggregations { get; } = aggregations;
    }

    public sealed class JoinStage(
        bool isLeft,
        QueryPlan right,
        IReadOnlyList<(string Left, string Right)> keys,
        IReadOnlyList<(string RightName, string OutputName)> rightColumns,
        IReadOnlyList<ColumnDefinition> leftColumns,
        IReadOnlyList<ColumnDefinition>? columns,
        QueryOperatorNode? source = null) : PlanStage(columns)
    {
        public QueryOperatorNode? Source { get; } = source;
        public bool IsLeft { get; } = isLeft;
        public QueryPlan Right { get; } = right;
        public IReadOnlyList<(string Left, string Right)> Keys { get; } = keys;
        public IReadOnlyList<(string RightName, string OutputName)> RightColumns { get; } = rightColumns;
        public IReadOnlyList<ColumnDefinition> LeftColumns { get; } = leftColumns;
    }

    public sealed class UnionStage(QueryPlan right, IReadOnlyList<ColumnDefinition> leftColumns, IReadOnlyList<ColumnDefinition>? columns, QueryOperatorNode? source = null) : PlanStage(columns)
    {
        public QueryOperatorNode? Source { get; } = source;
        public QueryPlan Right { get; } = right;
        public IReadOnlyList<ColumnDefinition> LeftColumns { get; } = leftColumns;
    }

    public sealed record PlanColumn(string Name, ExpressionNode Expression);

    public sealed record SortKey(ExpressionNode Expression, bool Descending, ScalarType Type);
}
