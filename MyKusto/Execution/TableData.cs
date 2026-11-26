namespace MyKusto
{
    public sealed record TableData(IReadOnlyList<ColumnDefinition> Columns, IReadOnlyList<IReadOnlyList<object?>> Rows)
    {
        public int GetOrdinal(string name)
        {
            for (var i = 0; i < Columns.Count; i++)
            {
                if (Columns[i].Name == name)
                    return i;
            }
            throw new InvalidOperationException($"Column '{name}' does not exist");
        }
    }
}
