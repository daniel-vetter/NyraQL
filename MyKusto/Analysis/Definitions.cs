namespace MyKusto
{
    public sealed record TableDefinition(string Name, IReadOnlyList<ColumnDefinition> Columns)
    {
        public ColumnDefinition? FindColumn(string name) => Columns.FirstOrDefault(c => c.Name == name);
    }

    public sealed record ColumnDefinition(string Name, ScalarType Type);

    public sealed record FunctionDefinition(string Name, IReadOnlyList<ParameterDefinition> Parameters, ScalarType? ReturnType = null, string? Description = null);

    public sealed record ParameterDefinition(string Name, ScalarType Type, bool IsRequired = true, string? Description = null);
}
