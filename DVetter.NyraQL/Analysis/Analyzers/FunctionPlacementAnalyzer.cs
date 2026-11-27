namespace DVetter.NyraQL
{
    public static class FunctionPlacementAnalyzer
    {
        public static IEnumerable<Diagnostic> Analyze(AnalysisContext context)
        {
            foreach (var call in context.Index.GetAll<FunctionCallExpressionNode>())
            {
                if (call.Error != null || call.Name.Error != null)
                    continue;

                var function = context.Model.FindFunction(call.Name.Text);
                if (function == null)
                    continue;

                var isQueryOperator = context.Index.GetParent(call) is FunctionCallOperatorNode;
                if (isQueryOperator && !function.HasTableInput)
                    yield return new Diagnostic(call.Name, $"Function '{function.Name}' cannot be used as a query operator");
                else if (!isQueryOperator && function.HasTableInput)
                    yield return new Diagnostic(call.Name, $"Function '{function.Name}' can only be used as a query operator after '|'");
            }
        }
    }
}
