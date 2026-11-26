namespace MyKusto
{
    public sealed class SqlTableSource : TableSource
    {
        public string? Table { get; init; }
        public string? Sql { get; init; }
        public required IReadOnlyList<SqlColumn> Columns { get; init; }
        public bool IsGlobal { get; init; }
        public override IReadOnlyList<ColumnDefinition> Schema => Columns.Select(c => new ColumnDefinition(c.Name, c.Type)).ToList();

        internal TableMapping ToMapping()
        {
            if ((Table == null) == (Sql == null))
                throw new ArgumentException($"Table '{Name}' needs either Table or Sql");
            var columns = Columns.Select(c => new ColumnMapping(c.Name, c.SqlName ?? c.Name, c.Storage, c.TimeZone)).ToList();
            return new TableMapping(Name, Table, columns, IsGlobal, Sql);
        }
    }
}
