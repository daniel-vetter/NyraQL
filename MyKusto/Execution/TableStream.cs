namespace MyKusto
{
    /// <summary>Eine Tabelle, deren Zeilen erst beim Lesen ermittelt werden.</summary>
    /// <param name="Columns">Die Spalten.</param>
    /// <param name="Rows">Die Zeilen; jeder Wert steht an der Position seiner Spalte.</param>
    public sealed record TableStream(IReadOnlyList<ColumnDefinition> Columns, IAsyncEnumerable<IReadOnlyList<object?>> Rows)
    {
        /// <summary>Liest alle Zeilen und liefert sie als <see cref="TableData"/>.</summary>
        public async ValueTask<TableData> ToTableDataAsync(CancellationToken cancellationToken = default)
        {
            var rows = new List<IReadOnlyList<object?>>();
            await foreach (var row in Rows.WithCancellation(cancellationToken))
                rows.Add(row);
            return new TableData(Columns, rows);
        }

        /// <summary>Lädt ein Ergebnis vollständig: ein <see cref="TableStream"/> wird zu <see cref="TableData"/>, andere Werte bleiben unverändert.</summary>
        public static async ValueTask<object?> MaterializeAsync(object? result, CancellationToken cancellationToken = default) =>
            result is TableStream stream ? await stream.ToTableDataAsync(cancellationToken) : result;

        /// <summary>Liefert die Position der Spalte mit diesem Namen.</summary>
        /// <exception cref="InvalidOperationException">Die Spalte gibt es nicht.</exception>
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
