namespace DVetter.NyraQL
{
    /// <summary>Limits for every execution. If one is exceeded, the query aborts with a <see cref="QueryLimitException"/>.</summary>
    /// <param name="MaxResultRows">Maximum number of result rows.</param>
    /// <param name="MaxDatabaseRows">Maximum number of rows read from the database.</param>
    /// <param name="Timeout">Maximum run time.</param>
    public sealed record ExecutionLimits(long? MaxResultRows = null, long? MaxDatabaseRows = null, TimeSpan? Timeout = null);

    /// <summary>One of the <see cref="ExecutionLimits"/> was exceeded. <see cref="QueryEngine.RunAsync(string, System.Data.Common.DbConnection, System.Collections.Generic.IReadOnlyDictionary{string, object}, System.Collections.Generic.IReadOnlyDictionary{string, object}, QueryPage, System.Data.Common.DbTransaction, System.Threading.CancellationToken)"/> returns it as an error in the result.</summary>
    public sealed class QueryLimitException(string message, Exception? innerException = null) : Exception(message, innerException);
}
