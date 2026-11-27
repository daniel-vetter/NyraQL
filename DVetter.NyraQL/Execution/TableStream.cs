namespace DVetter.NyraQL
{
    /// <summary>A table whose rows are only produced when read.</summary>
    /// <param name="Columns">The columns.</param>
    /// <param name="Rows">The rows; each value is at the position of its column.</param>
    public sealed record TableStream(IReadOnlyList<ColumnDefinition> Columns, IAsyncEnumerable<IReadOnlyList<object?>> Rows)
    {
        /// <summary>Reads all rows and returns them as <see cref="TableData"/>.</summary>
        public async ValueTask<TableData> ToTableDataAsync(CancellationToken cancellationToken = default)
        {
            var rows = new List<IReadOnlyList<object?>>();
            await foreach (var row in Rows.WithCancellation(cancellationToken))
                rows.Add(row);
            return new TableData(Columns, rows);
        }

        /// <summary>Fully loads a result: a <see cref="TableStream"/> becomes <see cref="TableData"/>; other values are returned unchanged.</summary>
        public static async ValueTask<object?> MaterializeAsync(object? result, CancellationToken cancellationToken = default) =>
            result is TableStream stream ? await stream.ToTableDataAsync(cancellationToken) : result;

        /// <summary>Returns the position of the column with this name.</summary>
        /// <exception cref="InvalidOperationException">The column does not exist.</exception>
        public static int GetOrdinal(IReadOnlyList<ColumnDefinition> columns, string name)
        {
            for (var i = 0; i < columns.Count; i++)
            {
                if (columns[i].Name == name)
                    return i;
            }
            throw new InvalidOperationException($"Column '{name}' does not exist");
        }
    }
}
