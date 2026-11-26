namespace MyKusto
{
    internal sealed class MemoryTableBuilder(string name) : IMemoryTableBuilder, IMemoryTableColumns
    {
        private readonly List<ColumnDefinition> _columns = [];
        private Func<TableSourceContext, TableStream>? _load;

        public IMemoryTableColumns Load(Func<TableSourceContext, TableStream> load)
        {
            _load = load;
            return this;
        }

        public IMemoryTable Data(TableData data)
        {
            _columns.AddRange(data.Columns);
            _load = _ => data.ToStream();
            return this;
        }

        public IMemoryTableColumns AddColumn(string columnName, ScalarType type)
        {
            if (_columns.Any(c => c.Name == columnName))
                throw new ArgumentException($"Column '{name}.{columnName}' is already defined", nameof(columnName));
            _columns.Add(new ColumnDefinition(columnName, type));
            return this;
        }

        public InMemoryTableSource Build()
        {
            if (_columns.Count == 0)
                throw new ArgumentException($"Table '{name}' needs at least one column");
            return new InMemoryTableSource { Name = name, Columns = _columns.ToList(), Load = _load! };
        }
    }
}
