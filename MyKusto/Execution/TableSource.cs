namespace MyKusto
{
    public closed class TableSource
    {
        public required string Name { get; init; }
        public abstract IReadOnlyList<ColumnDefinition> Schema { get; }
    }
}
