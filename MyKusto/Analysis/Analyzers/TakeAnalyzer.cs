namespace MyKusto
{
    public static class TakeAnalyzer
    {
        public static IEnumerable<Diagnostic> Analyze(AnalysisContext context)
        {
            foreach (var take in context.Index.GetAll<TakeOperatorNode>())
            {
                if (take.Count.Error != null)
                    continue;
                if (take.Count is not NumberLiteralExpressionNode number || number.Token.Text.Contains('.'))
                    yield return new Diagnostic(take.Count, "'take' expects a whole number, e.g. take 10");
            }
        }
    }
}
