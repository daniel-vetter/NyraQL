namespace DVetter.NyraQL
{
    public static class TakeAnalyzer
    {
        public static IEnumerable<Diagnostic> Analyze(AnalysisContext context)
        {
            var counts = context.Index.GetAll<TakeOperatorNode>().Select(t => (t.Count, "take"))
                .Concat(context.Index.GetAll<TopOperatorNode>().Select(t => (t.Count, "top")));
            foreach (var (count, keyword) in counts)
            {
                if (count.Error != null)
                    continue;
                if (Scopes.ResolveConstant(context, count) is not NumberLiteralExpressionNode number || number.Token.Text.Contains('.'))
                    yield return new Diagnostic(count, $"'{keyword}' expects a whole number, e.g. {keyword} 10");
            }
        }
    }
}
