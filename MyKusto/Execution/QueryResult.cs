namespace MyKusto
{
    public sealed record QueryResult(object? Value, IReadOnlyList<LanguageDiagnostic> Diagnostics, string? Error)
    {
        public bool IsSuccess => Error == null && Diagnostics.Count == 0;

        public static QueryResult Succeeded(object? value) => new(value, [], null);

        public static QueryResult Failed(IReadOnlyList<LanguageDiagnostic> diagnostics, string? error) => new(null, diagnostics, error ?? "The query cannot be executed");
    }
}
