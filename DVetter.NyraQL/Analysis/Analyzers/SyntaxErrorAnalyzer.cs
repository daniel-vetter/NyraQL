namespace DVetter.NyraQL
{
    public static class SyntaxErrorAnalyzer
    {
        public static IEnumerable<Diagnostic> Analyze(AnalysisContext context)
        {
            foreach (var node in context.Index.GetAll<SyntaxNode>())
            {
                if (node.Error != null)
                    yield return new Diagnostic(node, node.Error);
            }
        }
    }
}
