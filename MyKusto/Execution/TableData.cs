namespace MyKusto
{
    public sealed record TableData(IReadOnlyList<ColumnDefinition> Columns, IReadOnlyList<IReadOnlyList<object?>> Rows)
    {
        public int GetOrdinal(string name) => TableStream.GetOrdinal(Columns, name);
        public TableStream ToStream() => new(Columns, Rows.ToAsyncEnumerable());
    }
}
