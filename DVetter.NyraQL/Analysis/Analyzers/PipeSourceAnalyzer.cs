namespace DVetter.NyraQL
{
    public static class PipeSourceAnalyzer
    {
        public static IEnumerable<Diagnostic> Analyze(AnalysisContext context)
        {
            foreach (var pipe in context.Index.GetAll<PipeExpressionNode>())
            {
                var source = Scopes.GetOutputType(context, pipe.Source);
                if (source != null && source is not TableType)
                    yield return new Diagnostic(pipe.Pipe, $"Expected a table before '|', but got '{Types.GetDisplayName(source)}'");
            }
        }
    }
}
