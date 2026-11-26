namespace MyKusto
{
    public sealed class InMemoryTableSource : TableSource
    {
        public required IReadOnlyList<ColumnDefinition> Columns { get; init; }
        public required Func<TableSourceContext, TableStream> Load { get; init; }
        public override IReadOnlyList<ColumnDefinition> Schema => Columns;

        public static InMemoryTableSource From(string name, TableData data) => new()
        {
            Name = name,
            Columns = data.Columns,
            Load = _ => data.ToStream(),
        };
    }
}
