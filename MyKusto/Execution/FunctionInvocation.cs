namespace MyKusto
{
    public sealed record FunctionInvocation(TableData? Input, IReadOnlyDictionary<string, object?> Arguments)
    {
        public TableData Table => Input ?? throw new InvalidOperationException("The function has no table input");
        public T? Get<T>(string name) => Arguments.TryGetValue(name, out var value) && value is T typed ? typed : default;
        public bool Has(string name) => Arguments.TryGetValue(name, out var value) && value != null;
    }
}
