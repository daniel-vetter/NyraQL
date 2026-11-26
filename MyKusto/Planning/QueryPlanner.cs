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
                MissingQueryOperatorNode => throw new NotSupportedException("The query contains errors"),
            };
        }

        private static IReadOnlyList<PlanColumn> GetColumns(ProjectionListNode projections) =>
            projections.Projections
                .Select(p => new PlanColumn(
                    Scopes.GetProjectionName(p) ?? throw new NotSupportedException("Computed columns need a name"),
                    Scopes.GetProjectionExpression(p)))
                .ToList();
    }
}
