namespace MyKusto
{
    public sealed class QueryRuntimeException(string message, Exception? innerException = null) : Exception(message, innerException);
}
