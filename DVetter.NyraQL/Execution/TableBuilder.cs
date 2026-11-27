namespace DVetter.NyraQL
{
    internal sealed class TableBuilder(string name) : ITableBuilder
    {
        private ITable? _chosen;

        public ISqlTableColumns Sql(string sql) => Choose(new SqlTableBuilder(name, sql));

        public IMemoryTableColumns Load(Func<TableSourceContext, TableStream> load) => Choose(new MemoryTableBuilder(name, load));

        public ITable Data(TableData data) => Choose(new MemoryTableBuilder(name, _ => data.ToStream(), data.Columns));

        public TableSource Build(ITable result) => ReferenceEquals(result, _chosen) ? result switch
        {
            SqlTableBuilder sql => sql.Build(),
            MemoryTableBuilder memory => memory.Build(),
            _ => throw new ArgumentException($"Table '{name}' needs Sql, Load or Data"),
        } : throw new ArgumentException($"The configuration of table '{name}' must return the builder of its last step");

        private T Choose<T>(T table) where T : ITable
        {
            _chosen = table;
            return table;
        }
    }
}
