namespace DVetter.NyraQL
{
    /// <summary>A table that comes from an SQL query. The query is embedded into the generated SQL during planning.</summary>
    public sealed class SqlTableSource : TableSource
    {
        /// <summary>The SQL query. Placeholders such as <c>{tenant}</c> are bound from the context at execution time; if a value is missing, the query is not executed.</summary>
        public required string Sql { get; init; }
        /// <summary>The columns with their mapping to SQL.</summary>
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
