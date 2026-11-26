namespace MyKusto
{
    /// <summary>Kontext beim Laden einer <see cref="InMemoryTableSource"/>.</summary>
    public sealed record TableSourceContext
    {
        internal TableSourceContext(IReadOnlyDictionary<string, object?> values, CancellationToken cancellationToken)
        {
            Values = values;
            CancellationToken = cancellationToken;
        }

        /// <summary>Die beim Ausführen übergebenen Kontextwerte, etwa <c>tenant</c>.</summary>
        public IReadOnlyDictionary<string, object?> Values { get; internal init; }
        /// <summary>Bricht das Laden ab.</summary>
        public CancellationToken CancellationToken { get; internal init; }
    }
}
