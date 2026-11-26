using System.Globalization;

namespace MyKusto
{
    public static class QueryPlanner
    {
        public static QueryPlan Build(AnalysisContext context) => Build(context, context.Document.Expression);

        private static QueryPlan Build(AnalysisContext context, ExpressionNode expression)
        {
            var stages = new List<PlanStage>();
            AddStages(context, expression, stages);
            return new QueryPlan(context.Model, stages);
        }

        private static void AddStages(AnalysisContext context, ExpressionNode expression, List<PlanStage> stages)
        {
            switch (expression)
            {
                case NameReferenceNode name:
                    var table = context.Model.FindTable(name.Identifier.Text) ?? throw new NotSupportedException($"Unknown table '{name.Identifier.Text}'");
                    stages.Add(new ScanStage(table));
                    break;
                case ParenthesizedExpressionNode parenthesized:
                    AddStages(context, parenthesized.Expression, stages);
                    break;
                case PipeExpressionNode pipe:
                    AddStages(context, pipe.Source, stages);
                    stages.AddRange(CreateStages(context, pipe, stages[^1].Columns));
                    break;
                default:
                    throw new NotSupportedException("A query must start with a table");
            }
        }

        private static IEnumerable<PlanStage> CreateStages(AnalysisContext context, PipeExpressionNode pipe, IReadOnlyList<ColumnDefinition>? input)
        {
            var columns = Scopes.GetOutputColumns(context, pipe);
            return pipe.QueryOperator switch
            {
                WhereOperatorNode where => [new FilterStage(where.Condition, columns)],
                ProjectOperatorNode project => [new ProjectStage(GetColumns(project.Projections), columns)],
                ExtendOperatorNode extend => [new ExtendStage(GetColumns(extend.Projections), columns)],
                FunctionCallOperatorNode call => [new FunctionStage(
                    context.Model.FindFunction(call.Call.Name.Text) ?? throw new NotSupportedException($"Unknown function '{call.Call.Name.Text}'"),
                    call.Call,
                    Scopes.GetOutputType(context, pipe))],
                SortOperatorNode sort => [new SortStage(GetSortKeys(context, sort.Keys, descendingByDefault: false), columns)],
                TakeOperatorNode take => [new TakeStage(GetCount(take.Count, "take"), columns)],
                TopOperatorNode top => [new SortStage(GetSortKeys(context, top.Keys, descendingByDefault: true), columns), new TakeStage(GetCount(top.Count, "top"), columns)],
                SummarizeOperatorNode summarize => [new SummarizeStage(
                    summarize.Groups == null ? [] : GetColumns(summarize.Groups),
                    GetColumns(summarize.Aggregations, isAggregation: true),
                    columns)],
                DistinctOperatorNode distinct => [new SummarizeStage(GetColumns(distinct.Columns), [], columns)],
                CountOperatorNode => [new SummarizeStage([], [new PlanColumn("count", CountCall())], columns)],
                JoinOperatorNode join => [CreateJoin(context, join, input, columns)],
                MissingQueryOperatorNode => throw new NotSupportedException("The query contains errors"),
            };
        }

        private static JoinStage CreateJoin(AnalysisContext context, JoinOperatorNode join, IReadOnlyList<ColumnDefinition>? input, IReadOnlyList<ColumnDefinition>? columns)
        {
            var right = Build(context, join.Right);
            var rightColumns = right.Stages[^1].Columns ?? throw new NotSupportedException("The columns of the joined table are unknown");
            var left = input ?? throw new NotSupportedException("The columns before 'join' are unknown");
            var keys = join.Conditions.Conditions.Select(c => (c.Left.Text, c.RightColumn.Text)).ToList();
            return new JoinStage(join.IsLeftJoin, right, keys, Scopes.JoinColumns(left, rightColumns).RightNames, left, columns);
        }

        private static IReadOnlyList<SortKey> GetSortKeys(AnalysisContext context, SortKeyListNode keys, bool descendingByDefault) =>
            keys.Keys.Select(k => new SortKey(k.Expression, k.Direction == null ? descendingByDefault : k.IsDescending, Types.GetType(context, k.Expression))).ToList();

        private static long GetCount(ExpressionNode count, string keyword) =>
            count is NumberLiteralExpressionNode number ? long.Parse(number.Token.Text, CultureInfo.InvariantCulture) : throw new NotSupportedException($"'{keyword}' expects a whole number");

        private static FunctionCallExpressionNode CountCall() =>
            new(new TokenNode("", "count"), new TokenNode("", "("), new ArgumentListNode([], []), new TokenNode("", ")"));

        private static IReadOnlyList<PlanColumn> GetColumns(ProjectionListNode projections, bool isAggregation = false) =>
            projections.Projections
                .Select(p => new PlanColumn(
                    Scopes.GetProjectionName(p, isAggregation) ?? throw new NotSupportedException("Computed columns need a name"),
                    Scopes.GetProjectionExpression(p)))
                .ToList();
    }
}
