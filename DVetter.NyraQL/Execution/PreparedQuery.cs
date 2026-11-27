namespace DVetter.NyraQL
{
    /// <summary>A query checked and planned with <see cref="QueryEngine.Prepare"/>.</summary>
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

        /// <summary>The syntax tree and the language model of the script.</summary>
        public AnalysisContext Context { get; internal init; }
        /// <summary>The errors found by the check.</summary>
        public IReadOnlyList<Diagnostic> Diagnostics { get; internal init; }
        /// <summary>The plan with its SQL and in-memory parts; <c>null</c> if the script contains errors or could not be planned.</summary>
        public SplitPlan? Plan { get; internal init; }
        /// <summary>The generated SQL for the database part; <c>null</c> if everything runs in memory.</summary>
        public SqlQuery? Sql { get; internal init; }
        /// <summary>The message explaining why the query cannot be executed; otherwise <c>null</c>.</summary>
        public string? Error { get; internal init; }
        /// <summary>Whether the query can be executed.</summary>
        public bool CanExecute => Plan != null && (Sql != null || Plan.SqlStageCount == 0);
    }
}
