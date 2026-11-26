namespace MyKusto
{
    public sealed record FunctionInvocation(TableStream? Input, IReadOnlyDictionary<string, object?> Arguments, CancellationToken CancellationToken)
    {
        public TableStream Table => Input ?? throw new InvalidOperationException("The function has no table input");
        public T? Get<T>(string name) => Arguments.TryGetValue(name, out var value) && value is T typed ? typed : default;
        public bool Has(string name) => Arguments.TryGetValue(name, out var value) && value != null;
    }

    public static class FunctionImplementation
    {
        public static Func<FunctionInvocation, ValueTask<object?>> Sync(Func<FunctionInvocation, object?> implementation) =>
            invocation => ValueTask.FromResult(implementation(invocation));
    }
}
