namespace MyKusto
{
    public sealed class SqlTableSource : TableSource
    {
        private SqlTableSource(string? sqlName, string? sql, IReadOnlyList<ColumnMapping> columns, bool isGlobal)
        {
            SqlName = sqlName;
            Sql = sql;
            Columns = columns;
            IsGlobal = isGlobal;
        }

        public SqlTableSource(string sql, IReadOnlyList<ColumnMapping>? columns = null, bool isGlobal = false)
            : this(null, sql, columns ?? [], isGlobal)
        {
        }

        public string? SqlName { get; }
        public string? Sql { get; }
        public IReadOnlyList<ColumnMapping> Columns { get; }
        public bool IsGlobal { get; }

        public static SqlTableSource Table(string sqlName, IReadOnlyList<ColumnMapping>? columns = null, bool isGlobal = false) =>
            new(sqlName, null, columns ?? [], isGlobal);

        internal TableMapping ToMapping(string name, IReadOnlyList<ColumnDefinition> columns)
        {
            if (Columns.FirstOrDefault(m => columns.All(c => c.Name != m.Name)) is { } orphan)
                throw new ArgumentException($"Column mapping '{name}.{orphan.Name}' has no matching column");
            var mapped = columns.Select(c => Columns.FirstOrDefault(m => m.Name == c.Name) ?? new ColumnMapping(c.Name, c.Name)).ToList();
            return new TableMapping(name, SqlName, mapped, IsGlobal, Sql);
        }
    }
}
