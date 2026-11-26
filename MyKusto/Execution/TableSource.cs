namespace MyKusto
{
    public closed class TableSource
    {
        public abstract IReadOnlyList<ColumnDefinition> Schema { get; }
    }
}
