namespace DVetter.NyraQL
{
    public static class AggregateAnalyzer
    {
        public static IEnumerable<Diagnostic> Analyze(AnalysisContext context)
        {
            foreach (var call in context.Index.GetAll<FunctionCallExpressionNode>())
            {
                if (context.Model.FindFunction(call.Name.Text) is not { IsAggregate: true } function)
                    continue;

                if (context.Index.GetAncestors(call).OfType<FunctionCallExpressionNode>().Any(c => IsAggregate(context, c)))
                    yield return new Diagnostic(call.Name, "Aggregates cannot be nested");
                else if (GetAggregationList(context, call) == null)
                    yield return new Diagnostic(call.Name, $"Aggregate '{function.Name}' can only be used in 'summarize'");
            }

            foreach (var summarize in context.Index.GetAll<SummarizeOperatorNode>())
            {
                foreach (var projection in summarize.Aggregations.Projections)
                {
                    if (projection.Error != null)
                        continue;

                    var expression = Scopes.GetProjectionExpression(projection);
                    if (!ContainsAggregate(context, expression))
                    {
                        yield return new Diagnostic(expression, "Aggregation expected, e.g. count() or sum(value: amount)");
                        continue;
                    }

                    foreach (var column in GetColumnsOutsideAggregates(context, expression))
                        yield return new Diagnostic(column, $"Column '{column.Identifier.Text}' must be used inside an aggregate, e.g. max(value: {column.Identifier.Text})");
                }
            }
        }

        private static bool IsAggregate(AnalysisContext context, FunctionCallExpressionNode call) =>
            context.Model.FindFunction(call.Name.Text) is { IsAggregate: true };

        private static ProjectionListNode? GetAggregationList(AnalysisContext context, SyntaxNode node) =>
            context.Index.GetAncestors(node).OfType<ProjectionListNode>().FirstOrDefault() is { } list && Scopes.IsAggregationList(context, list) ? list : null;

        private static bool ContainsAggregate(AnalysisContext context, SyntaxNode node) =>
            node is FunctionCallExpressionNode call && IsAggregate(context, call) || node.GetChildren().Any(child => ContainsAggregate(context, child));

        private static IEnumerable<NameReferenceNode> GetColumnsOutsideAggregates(AnalysisContext context, SyntaxNode node)
        {
            if (node is FunctionCallExpressionNode call && IsAggregate(context, call))
                yield break;
            if (node is NameReferenceNode name && (Scopes.IsColumn(context, name) || Scopes.FindScalarLet(context, name) == null))
                yield return name;
            foreach (var child in node.GetChildren())
            {
                foreach (var column in GetColumnsOutsideAggregates(context, child))
                    yield return column;
            }
        }
    }
}
