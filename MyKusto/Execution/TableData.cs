namespace MyKusto
{
    /// <summary>Eine vollständig geladene Tabelle.</summary>
    /// <param name="Columns">Die Spalten.</param>
    /// <param name="Rows">Die Zeilen; jeder Wert steht an der Position seiner Spalte.</param>
    public sealed record TableData(IReadOnlyList<ColumnDefinition> Columns, IReadOnlyList<IReadOnlyList<object?>> Rows)
    {
        /// <summary>Liefert die Position der Spalte mit diesem Namen.</summary>
        /// <exception cref="InvalidOperationException">Die Spalte gibt es nicht.</exception>
        public int GetOrdinal(string name) => TableStream.GetOrdinal(Columns, name);
        /// <summary>Liefert die Daten als <see cref="TableStream"/>.</summary>
        public TableStream ToStream() => new(Columns, Rows.ToAsyncEnumerable());
    }
}
