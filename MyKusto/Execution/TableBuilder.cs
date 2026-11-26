namespace MyKusto
{
    public sealed class TableBuilder
    {
        private readonly string _name;
        private readonly List<SqlColumn> _columns = [];
        private string? _table;
        private string? _sql;
        private Func<TableSourceContext, TableStream>? _load;
        private bool _isGlobal;

        internal TableBuilder(string name)
        {
            _name = name;
        }

        public TableBuilder FromTable(string table)
        {
            _table = table;
            return this;
        }

        public TableBuilder FromSql(string sql)
        {
            _sql = sql;
            return this;
        }

        public TableBuilder FromMemory(Func<TableSourceContext, TableStream> load)
        {
            _load = load;
            return this;
        }

        public TableBuilder FromData(TableData data)
        {
            if (_columns.Count == 0)
            {
                foreach (var column in data.Columns)
                    Column(column.Name, column.Type);
            }
            return FromMemory(_ => data.ToStream());
        }

        public TableBuilder Column(string name, ScalarType type, string? sqlName = null, DateTimeStorage storage = DateTimeStorage.Utc, string? timeZone = null)
        {
            if (_columns.Any(c => c.Name == name))
                throw new ArgumentException($"Column '{_name}.{name}' is already defined", nameof(name));
            _columns.Add(new SqlColumn { Name = name, Type = type, SqlName = sqlName, Storage = storage, TimeZone = timeZone });
            return this;
        }

        public TableBuilder Global()
        {
            _isGlobal = true;
            return this;
        }

        internal TableSource Build()
        {
            var sources = new object?[] { _table, _sql, _load }.Count(s => s != null);
            if (sources != 1)
                throw new ArgumentException($"Table '{_name}' needs exactly one of FromTable, FromSql, FromMemory or FromData");
            if (_columns.Count == 0)
                throw new ArgumentException($"Table '{_name}' needs at least one column");

            if (_load != null)
            {
                if (_isGlobal || _columns.Any(c => c.SqlName != null || c.Storage != DateTimeStorage.Utc))
                    throw new ArgumentException($"Table '{_name}' is read from memory; Global, sqlName and storage only apply to SQL tables");
                return new InMemoryTableSource { Columns = _columns.Select(c => new ColumnDefinition(c.Name, c.Type)).ToList(), Load = _load };
            }
            return new SqlTableSource { Table = _table, Sql = _sql, Columns = _columns.ToList(), IsGlobal = _isGlobal };
        }
    }
}
