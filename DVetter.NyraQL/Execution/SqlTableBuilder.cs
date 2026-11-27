namespace DVetter.NyraQL
{
    internal sealed class SqlTableBuilder(string name, string sql) : ISqlTableColumns
    {
        private readonly List<SqlColumn> _columns = [];

        public ISqlTableColumns Column(string columnName, ScalarType type, string? sqlName = null, DateTimeStorage storage = DateTimeStorage.Utc, string? timeZone = null)
        {
            if (_columns.Any(c => c.Name == columnName))
                throw new ArgumentException($"Column '{name}.{columnName}' is already defined", nameof(columnName));
            _columns.Add(new SqlColumn { Name = columnName, Type = type, SqlName = sqlName, Storage = storage, TimeZone = timeZone });
            return this;
        }

        public SqlTableSource Build()
        {
            if (_columns.Count == 0)
                throw new ArgumentException($"Table '{name}' needs at least one column");
            return new SqlTableSource { Name = name, Sql = sql, Columns = _columns.ToList() };
        }
    }
}
