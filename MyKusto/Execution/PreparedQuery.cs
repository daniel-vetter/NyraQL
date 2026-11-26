namespace MyKusto
{
    public sealed record PreparedQuery(AnalysisContext Context, IReadOnlyList<Diagnostic> Diagnostics, SplitPlan? Plan, SqlQuery? Sql, string? Error)
    {
        public bool CanExecute => Plan != null && (Sql != null || Plan.SqlStageCount == 0);
    }
}
