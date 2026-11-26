namespace MyKusto
{
    internal sealed class SqlTableBuilder(string name) : ISqlTableBuilder, ISqlTableColumns
    {
        private readonly List<SqlColumn> _columns = [];
        private string? _table;
        private string? _sql;
        private bool _isGlobal;

        public ISqlTableColumns Sql(string sql)
        {
            _sql = sql;
            return this;
        }

        public ISqlTableColumns Table(string table)
        {
            _table = table;
            return this;
        }

        public ISqlTableColumns AddColumn(string columnName, ScalarType type, string? sqlName = null, DateTimeStorage storage = DateTimeStorage.Utc, string? timeZone = null)
        {
            if (_columns.Any(c => c.Name == columnName))
                throw new ArgumentException($"Column '{name}.{columnName}' is already defined", nameof(columnName));
            _columns.Add(new SqlColumn { Name = columnName, Type = type, SqlName = sqlName, Storage = storage, TimeZone = timeZone });
            return this;
        }

        public ISqlTableColumns Global()
        {
            _isGlobal = true;
            return this;
        }

        public SqlTableSource Build()
        {
            if (_columns.Count == 0)
                throw new ArgumentException($"Table '{name}' needs at least one column");
            return new SqlTableSource { Name = name, Table = _table, Sql = _sql, Columns = _columns.ToList(), IsGlobal = _isGlobal };
        }
    }
}
