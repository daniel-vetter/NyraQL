namespace MyKusto
{
    public static class QueryPlanner
    {
        public static QueryPlan Build(AnalysisContext context)
        {
            var stages = new List<PlanStage>();
            AddStages(context, context.Document.Expression, stages);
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
                    stages.Add(CreateStage(context, pipe));
                    break;
                default:
                    throw new NotSupportedException("A query must start with a table");
            }
        }

        private static PlanStage CreateStage(AnalysisContext context, PipeExpressionNode pipe)
        {
            var columns = Scopes.GetOutputColumns(context, pipe);
            return pipe.QueryOperator switch
            {
                WhereOperatorNode where => new FilterStage(where.Condition, columns),
                ProjectOperatorNode project => new ProjectStage(GetColumns(project.Projections), columns),
                ExtendOperatorNode extend => new ExtendStage(GetColumns(extend.Projections), columns),
                FunctionCallOperatorNode call => new FunctionStage(
                    context.Model.FindFunction(call.Call.Name.Text) ?? throw new NotSupportedException($"Unknown function '{call.Call.Name.Text}'"),
                    call.Call,
                    Scopes.GetOutputType(context, pipe)),
                SortOperatorNode sort => new SortStage(
                    sort.Keys.Keys.Select(k => new SortKey(k.Expression, k.IsDescending, Types.GetType(context, k.Expression))).ToList(),
                    columns),
                TakeOperatorNode take => new TakeStage(
                    take.Count is NumberLiteralExpressionNode number ? long.Parse(number.Token.Text, System.Globalization.CultureInfo.InvariantCulture) : throw new NotSupportedException("'take' expects a whole number"),
                    columns),
                SummarizeOperatorNode summarize => new SummarizeStage(
                    summarize.Groups == null ? [] : GetColumns(summarize.Groups),
                    GetColumns(summarize.Aggregations, isAggregation: true),
                    columns),
                MissingQueryOperatorNode => throw new NotSupportedException("The query contains errors"),
            };
        }

        private static IReadOnlyList<PlanColumn> GetColumns(ProjectionListNode projections, bool isAggregation = false) =>
            projections.Projections
                .Select(p => new PlanColumn(
                    Scopes.GetProjectionName(p, isAggregation) ?? throw new NotSupportedException("Computed columns need a name"),
                    Scopes.GetProjectionExpression(p)))
                .ToList();
    }
}
