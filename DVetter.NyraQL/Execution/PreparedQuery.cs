namespace DVetter.NyraQL
{
    /// <summary>A query checked and planned with <see cref="QueryEngine.Prepare"/>.</summary>
    public sealed record PreparedQuery
    {
        internal PreparedQuery(AnalysisContext context, IReadOnlyList<Diagnostic> diagnostics, SplitPlan? plan, SqlQuery? sql, string? error, DataType? returnType = null, QueryPage? page = null, IReadOnlyList<Diagnostic>? warnings = null)
        {
            Context = context;
            Diagnostics = diagnostics;
            Plan = plan;
            Sql = sql;
            Error = error;
            ReturnType = returnType;
            Page = page;
            Warnings = warnings ?? [];
        }

        /// <summary>The syntax tree and the language model of the script.</summary>
        public AnalysisContext Context { get; internal init; }
        /// <summary>The errors found by the check.</summary>
        public IReadOnlyList<Diagnostic> Diagnostics { get; internal init; }
        /// <summary>
        /// Hints that do not prevent running: steps that read a whole database table into memory because nothing before them
        /// narrows the rows in the database. An application can show them or refuse to save such a query.
        /// </summary>
        public IReadOnlyList<Diagnostic> Warnings { get; internal init; }
        /// <summary>The plan with its SQL and in-memory parts; <c>null</c> if the script contains errors or could not be planned.</summary>
        public SplitPlan? Plan { get; internal init; }
        /// <summary>The generated SQL for the database part; <c>null</c> if everything runs in memory.</summary>
        public SqlQuery? Sql { get; internal init; }
        /// <summary>The message explaining why the query cannot be executed; otherwise <c>null</c>.</summary>
        public string? Error { get; internal init; }
        /// <summary>
        /// What the script returns: a <see cref="TableType"/> with its columns, a <see cref="ScalarType"/> or a custom <see cref="OpaqueType"/> such as a chart.
        /// <c>null</c> if the script contains errors or the type is not known before running.
        /// </summary>
        public DataType? ReturnType { get; internal init; }
        /// <summary>The page this query was prepared for; <see cref="Plan"/> and <see cref="Sql"/> then contain it. <c>null</c> without a page or if the script does not return a table.</summary>
        public QueryPage? Page { get; internal init; }
        /// <summary>Whether the query can be executed.</summary>
        public bool CanExecute => Plan != null && (Sql != null || Plan.SqlStageCount == 0);
    }
}
