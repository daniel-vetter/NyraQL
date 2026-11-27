namespace DVetter.NyraQL
{
    /// <summary>A runtime error in the script, such as a division by 0. Custom functions throw it to report an error to the user; <see cref="QueryEngine.RunAsync(string, System.Data.Common.DbConnection, System.Collections.Generic.IReadOnlyDictionary{string, object}, System.Collections.Generic.IReadOnlyDictionary{string, object}, QueryPage, System.Data.Common.DbTransaction, System.Threading.CancellationToken)"/> returns it as an error in the result.</summary>
    public sealed class QueryRuntimeException(string message, Exception? innerException = null) : Exception(message, innerException);
}
