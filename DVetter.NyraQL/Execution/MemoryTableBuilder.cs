namespace DVetter.NyraQL
{
    internal sealed class MemoryTableBuilder(string name, Func<TableSourceContext, TableStream> load, IEnumerable<ColumnDefinition>? columns = null) : IMemoryTableColumns
    {
        private readonly List<ColumnDefinition> _columns = [.. columns ?? []];

        public IMemoryTableColumns Column(string columnName, ScalarType type)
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
            return new InMemoryTableSource { Name = name, Columns = _columns.ToList(), Load = load };
        }
    }
}
