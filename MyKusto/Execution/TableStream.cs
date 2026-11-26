namespace MyKusto
{
    public sealed record TableStream(IReadOnlyList<ColumnDefinition> Columns, IAsyncEnumerable<IReadOnlyList<object?>> Rows)
    {
        public async ValueTask<TableData> ToTableDataAsync(CancellationToken cancellationToken = default)
        {
            var rows = new List<IReadOnlyList<object?>>();
            await foreach (var row in Rows.WithCancellation(cancellationToken))
                rows.Add(row);
            return new TableData(Columns, rows);
        }

        public static async ValueTask<object?> MaterializeAsync(object? result, CancellationToken cancellationToken = default) =>
            result is TableStream stream ? await stream.ToTableDataAsync(cancellationToken) : result;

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
