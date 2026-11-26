namespace MyKusto
{
    public sealed record QueryResult
    {
        internal QueryResult(object? value, IReadOnlyList<LanguageDiagnostic> diagnostics, string? error)
        {
            Value = value;
            Diagnostics = diagnostics;
            Error = error;
        }

        public object? Value { get; internal init; }
        public IReadOnlyList<LanguageDiagnostic> Diagnostics { get; internal init; }
        public string? Error { get; internal init; }
        public bool IsSuccess => Error == null && Diagnostics.Count == 0;

        internal static QueryResult Succeeded(object? value) => new(value, [], null);

        internal static QueryResult Failed(IReadOnlyList<LanguageDiagnostic> diagnostics, string? error) => new(null, diagnostics, error ?? "The query cannot be executed");
    }
}
