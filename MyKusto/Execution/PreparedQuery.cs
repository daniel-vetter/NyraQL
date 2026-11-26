namespace MyKusto
{
    public sealed record PreparedQuery
    {
        internal PreparedQuery(AnalysisContext context, IReadOnlyList<Diagnostic> diagnostics, SplitPlan? plan, SqlQuery? sql, string? error)
        {
            Context = context;
            Diagnostics = diagnostics;
            Plan = plan;
            Sql = sql;
            Error = error;
        }

        public AnalysisContext Context { get; internal init; }
        public IReadOnlyList<Diagnostic> Diagnostics { get; internal init; }
        public SplitPlan? Plan { get; internal init; }
        public SqlQuery? Sql { get; internal init; }
        public string? Error { get; internal init; }
        public bool CanExecute => Plan != null && (Sql != null || Plan.SqlStageCount == 0);
    }
}
