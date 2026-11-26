namespace MyKusto
{
    public sealed class SqlMapping
    {
        private readonly Dictionary<string, TableMapping> _tables;

        public SqlMapping(IEnumerable<TableMapping> tables)
        {
            _tables = tables.ToDictionary(t => t.Name);
        }

        public TableMapping? FindTable(string name) => _tables.GetValueOrDefault(name);

        public IEnumerable<string> Validate(LanguageModel model)
        {
            foreach (var table in model.Tables)
            {
                var tableMapping = FindTable(table.Name);
                if (tableMapping == null)
                {
                    yield return $"Table '{table.Name}' has no SQL mapping";
                    continue;
                }

                foreach (var column in table.Columns)
                {
                    if (tableMapping.FindColumn(column.Name) == null)
                        yield return $"Column '{table.Name}.{column.Name}' has no SQL mapping";
                }
            }
        }
    }

    public sealed record TableMapping(string Name, string SqlName, IReadOnlyList<ColumnMapping> Columns)
    {
        public ColumnMapping? FindColumn(string name) => Columns.FirstOrDefault(c => c.Name == name);
    }

    public sealed record ColumnMapping(string Name, string SqlName);
}
