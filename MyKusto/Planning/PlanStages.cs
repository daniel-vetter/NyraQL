namespace MyKusto
{
    public sealed record QueryPlan(LanguageModel Model, IReadOnlyList<PlanStage> Stages);

    public closed class PlanStage(IReadOnlyList<ColumnDefinition>? columns)
    {
        public IReadOnlyList<ColumnDefinition>? Columns { get; } = columns;
    }

    public sealed class ScanStage(TableDefinition table) : PlanStage(table.Columns)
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

    public sealed class FunctionStage(FunctionDefinition function, FunctionCallExpressionNode call, DataType? outputType) : PlanStage((outputType as TableDataType)?.Columns)
    {
        public FunctionDefinition Function { get; } = function;
        public FunctionCallExpressionNode Call { get; } = call;
        public DataType? OutputType { get; } = outputType;
    }

    public sealed record PlanColumn(string Name, ExpressionNode Expression);
}
