namespace MyKusto
{
    public sealed class SqlMapping
    {
        private readonly Dictionary<string, TableMapping> _tables;

        public SqlMapping(IEnumerable<TableMapping> tables)
        {
            _tables = tables.ToDictionary(t => t.Name);
            foreach (var table in _tables.Values)
            {
                if ((table.SqlName == null) == (table.Sql == null))
                    throw new ArgumentException($"Table '{table.Name}' needs either a SQL table name or a SQL query", nameof(tables));
                if (table.Sql != null)
                    SqlTemplate.GetPlaceholders(table.Sql);
                foreach (var column in table.Columns)
                {
                    if ((column.Storage == DateTimeStorage.LocalTime) != (column.TimeZone != null))
                        throw new ArgumentException($"Column '{table.Name}.{column.Name}' needs a TimeZone exactly when its storage is LocalTime", nameof(tables));
                }
            }
        }

        public TableMapping? FindTable(string name) => _tables.GetValueOrDefault(name);

        public IEnumerable<string> Validate(LanguageModel model, bool requireContext = false)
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

                if (requireContext && !tableMapping.IsGlobal && (tableMapping.Sql == null || SqlTemplate.GetPlaceholders(tableMapping.Sql).Count == 0))
                    yield return $"Table '{table.Name}' uses no context value such as {{tenant}}; mark it with IsGlobal if all users may see all rows";
            }
        }
    }

    public sealed record TableMapping(string Name, string? SqlName, IReadOnlyList<ColumnMapping> Columns, bool IsGlobal = false, string? Sql = null)
    {
        public TableMapping(string Name, IReadOnlyList<ColumnMapping> Columns, string Sql, bool IsGlobal = false)
            : this(Name, null, Columns, IsGlobal, Sql)
        {
        }

        public ColumnMapping? FindColumn(string name) => Columns.FirstOrDefault(c => c.Name == name);
    }

    public sealed record ColumnMapping(string Name, string SqlName, DateTimeStorage Storage = DateTimeStorage.Utc, string? TimeZone = null);

    public enum DateTimeStorage
    {
        Utc,
        WithTimeZone,
        LocalTime,
    }
}
