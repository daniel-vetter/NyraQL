namespace DVetter.NyraQL
{
    /// <summary>A table provided by an engine: either <see cref="SqlTableSource"/> or <see cref="InMemoryTableSource"/>.</summary>
    public closed class TableSource
    {
        /// <summary>The name of the table in the language.</summary>
        public required string Name { get; init; }
        /// <summary>The columns of the table with name and type.</summary>
        public abstract IReadOnlyList<ColumnDefinition> Schema { get; }
    }
}
