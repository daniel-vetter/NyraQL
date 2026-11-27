namespace DVetter.NyraQL
{
    /// <summary>
    /// A condition of the query on a column of an <see cref="InMemoryTableSource"/>, such as <c>ts &gt;= 2026-08-29</c>.
    /// It is a hint: the source may use it to load less, but the engine applies the condition again afterwards,
    /// so ignoring it or loading more never changes the result.
    /// </summary>
    public sealed record SourceFilter
    {
        internal SourceFilter(string column, FilterOperator @operator, object? value, IReadOnlyList<object?>? values = null)
        {
            Column = column;
            Operator = @operator;
            Value = value;
            Values = values ?? [];
        }

        /// <summary>The column the condition applies to.</summary>
        public string Column { get; internal init; }
        /// <summary>The comparison.</summary>
        public FilterOperator Operator { get; internal init; }
        /// <summary>The value to compare with; <c>null</c> for <see cref="FilterOperator.In"/>.</summary>
        public object? Value { get; internal init; }
        /// <summary>The allowed values for <see cref="FilterOperator.In"/>; empty otherwise.</summary>
        public IReadOnlyList<object?> Values { get; internal init; }
    }
}
