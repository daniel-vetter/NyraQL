namespace MyKusto
{
    public static class SemanticAnalyzer
    {
        private static readonly Func<AnalysisContext, IEnumerable<Diagnostic>>[] Analyzers =
        [
            SyntaxErrorAnalyzer.Analyze,
            NameAnalyzer.Analyze,
            ProjectionAnalyzer.Analyze,
            FunctionCallAnalyzer.Analyze,
            FunctionPlacementAnalyzer.Analyze,
            PipeSourceAnalyzer.Analyze,
        ];

        public static IReadOnlyList<Diagnostic> Analyze(AnalysisContext context)
        {
            return Analyzers.SelectMany(analyze => analyze(context)).ToList();
        }
    }
}
