namespace MyKusto
{
    /// <summary>Das Ergebnis von <see cref="QueryEngine.RunAsync(string, System.Data.Common.DbConnection, System.Collections.Generic.IReadOnlyDictionary{string, object}, System.Collections.Generic.IReadOnlyDictionary{string, object}, System.Data.Common.DbTransaction, System.Threading.CancellationToken)"/>: der Wert oder die Fehler.</summary>
    public sealed record QueryResult
    {
        internal QueryResult(object? value, IReadOnlyList<LanguageDiagnostic> diagnostics, string? error)
        {
            Value = value;
            Diagnostics = diagnostics;
            Error = error;
        }

        /// <summary>Der Wert des letzten Ausdrucks im Skript, bei Tabellen vollständig geladen als <see cref="TableData"/>; <c>null</c> bei einem Fehler.</summary>
        public object? Value { get; internal init; }
        /// <summary>Die Fehler im Skript mit Position und Meldung.</summary>
        public IReadOnlyList<LanguageDiagnostic> Diagnostics { get; internal init; }
        /// <summary>Die Fehlermeldung, wenn die Abfrage nicht ausgeführt werden konnte oder zur Laufzeit abbrach.</summary>
        public string? Error { get; internal init; }
        /// <summary>Ob die Ausführung ohne Fehler durchlief.</summary>
        public bool IsSuccess => Error == null && Diagnostics.Count == 0;

        internal static QueryResult Succeeded(object? value) => new(value, [], null);

        internal static QueryResult Failed(IReadOnlyList<LanguageDiagnostic> diagnostics, string? error) => new(null, diagnostics, error ?? "The query cannot be executed");
    }
}
