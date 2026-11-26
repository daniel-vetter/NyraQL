namespace MyKusto
{
    public sealed record TableSourceContext
    {
        internal TableSourceContext(IReadOnlyDictionary<string, object?> values, CancellationToken cancellationToken)
        {
            Values = values;
            CancellationToken = cancellationToken;
        }

        public IReadOnlyDictionary<string, object?> Values { get; internal init; }
        public CancellationToken CancellationToken { get; internal init; }
    }
}
