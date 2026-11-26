namespace MyKusto
{
    /// <summary>Ein Laufzeitfehler im Skript, etwa eine Division durch 0. Eigene Funktionen werfen sie, um einen Fehler für den Nutzer zu melden; <see cref="QueryEngine.RunAsync(string, System.Data.Common.DbConnection, System.Collections.Generic.IReadOnlyDictionary{string, object}, System.Collections.Generic.IReadOnlyDictionary{string, object}, System.Data.Common.DbTransaction, System.Threading.CancellationToken)"/> liefert sie als Fehler im Ergebnis.</summary>
    public sealed class QueryRuntimeException(string message, Exception? innerException = null) : Exception(message, innerException);
}
