namespace DVetter.NyraQL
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
            AggregateAnalyzer.Analyze,
            TakeAnalyzer.Analyze,
            TypeAnalyzer.Analyze,
            JoinAnalyzer.Analyze,
            ReshapeAnalyzer.Analyze,
        ];

        public static IReadOnlyList<Diagnostic> Analyze(AnalysisContext context, IEnumerable<Func<AnalysisContext, IEnumerable<Diagnostic>>>? additionalAnalyzers = null)
        {
            return Analyzers.Concat(additionalAnalyzers ?? []).SelectMany(analyze => analyze(context)).ToList();
        }
    }
}
