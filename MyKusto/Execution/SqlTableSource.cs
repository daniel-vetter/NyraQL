namespace MyKusto
{
    public sealed class SqlTableSource : TableSource
    {
        public required string Sql { get; init; }
        public required IReadOnlyList<SqlColumn> Columns { get; init; }
        public override IReadOnlyList<ColumnDefinition> Schema => Columns.Select(c => new ColumnDefinition(c.Name, c.Type)).ToList();

        internal TableMapping ToMapping()
        {
            var columns = Columns.Select(c => new ColumnMapping(c.Name, c.SqlName ?? c.Name, c.Storage, c.TimeZone)).ToList();
            return new TableMapping(Name, null, columns, Sql);
        }
    }
}
