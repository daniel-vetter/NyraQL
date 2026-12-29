namespace DVetter.NyraQL
{
    /// <summary>The result of <see cref="QueryEngine.RunAsync(string, System.Data.Common.DbConnection, System.Collections.Generic.IReadOnlyDictionary{string, object}, System.Collections.Generic.IReadOnlyDictionary{string, object}, QueryPage, System.Data.Common.DbTransaction, System.Threading.CancellationToken)"/>: the value or the errors.</summary>
    public sealed record QueryResult
    {
        internal QueryResult(object? value, IReadOnlyList<LanguageDiagnostic> diagnostics, string? error, bool hasMore = false, IReadOnlyList<LanguageDiagnostic>? warnings = null)
        {
            Value = value;
            Diagnostics = diagnostics;
            Error = error;
            HasMore = hasMore;
            Warnings = warnings ?? [];
        }

        /// <summary>The value of the last expression in the script, with tables fully loaded as <see cref="TableData"/>; <c>null</c> on error.</summary>
        public object? Value { get; internal init; }
        /// <summary>The errors in the script with position and message.</summary>
        public IReadOnlyList<LanguageDiagnostic> Diagnostics { get; internal init; }
        /// <summary>The warnings of the query with position and message, see <see cref="PreparedQuery.Warnings"/>. They do not make the run fail.</summary>
        public IReadOnlyList<LanguageDiagnostic> Warnings { get; internal init; }
        /// <summary>The error message if the query could not be executed or aborted at run time.</summary>
        public string? Error { get; internal init; }
        /// <summary>Whether rows follow after the requested <see cref="QueryPage"/>. Always <c>false</c> without a page or if the script does not return a table.</summary>
        public bool HasMore { get; internal init; }
        /// <summary>Whether the execution completed without errors.</summary>
        public bool IsSuccess => Error == null && Diagnostics.Count == 0;

        internal static QueryResult Succeeded(object? value, IReadOnlyList<LanguageDiagnostic> warnings, bool hasMore = false) => new(value, [], null, hasMore, warnings);

        internal static QueryResult Failed(IReadOnlyList<LanguageDiagnostic> diagnostics, string? error) => new(null, diagnostics, error ?? "The query cannot be executed");
    }
}
