namespace MyKusto
{
    /// <summary>Context for loading an <see cref="InMemoryTableSource"/>.</summary>
    public sealed record TableSourceContext
    {
        internal TableSourceContext(IReadOnlyDictionary<string, object?> values, CancellationToken cancellationToken)
        {
            Values = values;
            CancellationToken = cancellationToken;
        }

        /// <summary>The context values passed at execution time, such as <c>tenant</c>.</summary>
        public IReadOnlyDictionary<string, object?> Values { get; internal init; }
        /// <summary>Cancels loading.</summary>
        public CancellationToken CancellationToken { get; internal init; }
    }
}
