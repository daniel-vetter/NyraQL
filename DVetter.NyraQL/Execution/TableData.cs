namespace DVetter.NyraQL
{
    /// <summary>A fully loaded table.</summary>
    /// <param name="Columns">The columns.</param>
    /// <param name="Rows">The rows; each value is at the position of its column.</param>
    public sealed record TableData(IReadOnlyList<ColumnDefinition> Columns, IReadOnlyList<IReadOnlyList<object?>> Rows)
    {
        /// <summary>Returns the position of the column with this name.</summary>
        /// <exception cref="InvalidOperationException">The column does not exist.</exception>
        public int GetOrdinal(string name) => TableStream.GetOrdinal(Columns, name);
        /// <summary>Returns the data as a <see cref="TableStream"/>.</summary>
        public TableStream ToStream() => new(Columns, Rows.ToAsyncEnumerable());
    }
}
