namespace MyKusto
{
    /// <summary>Eine Tabelle, die aus einer SQL-Abfrage stammt. Die Abfrage wird beim Planen in die erzeugte SQL eingebettet.</summary>
    public sealed class SqlTableSource : TableSource
    {
        /// <summary>Die SQL-Abfrage. Platzhalter wie <c>{tenant}</c> werden beim Ausführen aus dem Kontext gebunden; fehlt ein Wert, wird die Abfrage nicht ausgeführt.</summary>
        public required string Sql { get; init; }
        /// <summary>Die Spalten mit ihrer Abbildung auf SQL.</summary>
        public required IReadOnlyList<SqlColumn> Columns { get; init; }
        /// <inheritdoc/>
        public override IReadOnlyList<ColumnDefinition> Schema => Columns.Select(c => new ColumnDefinition(c.Name, c.Type)).ToList();

        internal TableMapping ToMapping()
        {
            var columns = Columns.Select(c => new ColumnMapping(c.Name, c.SqlName ?? c.Name, c.Storage, c.TimeZone)).ToList();
            return new TableMapping(Name, null, columns, Sql);
        }
    }
}
