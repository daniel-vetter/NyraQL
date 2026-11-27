namespace DVetter.NyraQL
{
    /// <summary>Context for loading an <see cref="InMemoryTableSource"/>.</summary>
    public sealed record TableSourceContext
    {
        internal TableSourceContext(IReadOnlyDictionary<string, object?> values, CancellationToken cancellationToken, IReadOnlyList<string>? columns = null, IReadOnlyList<SourceFilter>? filters = null)
        {
            Values = values;
            CancellationToken = cancellationToken;
            Columns = columns ?? [];
            Filters = filters ?? [];
        }

        /// <summary>The context values passed at execution time, such as <c>tenant</c>.</summary>
        public IReadOnlyDictionary<string, object?> Values { get; internal init; }
        /// <summary>Cancels loading.</summary>
        public CancellationToken CancellationToken { get; internal init; }
        /// <summary>The columns the query needs. Loading only these is enough; empty if unknown.</summary>
        public IReadOnlyList<string> Columns { get; internal init; }
        /// <summary>Conditions of the query on single columns, combined with <c>and</c>. They are hints, see <see cref="SourceFilter"/>.</summary>
        public IReadOnlyList<SourceFilter> Filters { get; internal init; }
    }
}
