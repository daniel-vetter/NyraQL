namespace MyKusto
{
    /// <summary>Grenzen für jede Ausführung. Wird eine überschritten, bricht die Abfrage mit einer <see cref="QueryLimitException"/> ab.</summary>
    /// <param name="MaxResultRows">Höchstzahl der Ergebniszeilen.</param>
    /// <param name="MaxDatabaseRows">Höchstzahl der aus der Datenbank gelesenen Zeilen.</param>
    /// <param name="Timeout">Maximale Laufzeit.</param>
    public sealed record ExecutionLimits(long? MaxResultRows = null, long? MaxDatabaseRows = null, TimeSpan? Timeout = null);

    /// <summary>Eine der <see cref="ExecutionLimits"/> wurde überschritten. <see cref="QueryEngine.RunAsync(string, System.Data.Common.DbConnection, System.Collections.Generic.IReadOnlyDictionary{string, object}, System.Collections.Generic.IReadOnlyDictionary{string, object}, System.Data.Common.DbTransaction, System.Threading.CancellationToken)"/> liefert sie als Fehler im Ergebnis.</summary>
    public sealed class QueryLimitException(string message, Exception? innerException = null) : Exception(message, innerException);
}
