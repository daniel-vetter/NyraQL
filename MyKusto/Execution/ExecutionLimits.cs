namespace MyKusto
{
    public sealed record ExecutionLimits(long? MaxResultRows = null, long? MaxDatabaseRows = null, TimeSpan? Timeout = null);

    public sealed class QueryLimitException(string message, Exception? innerException = null) : Exception(message, innerException);
}
