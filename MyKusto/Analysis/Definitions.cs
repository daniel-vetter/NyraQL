namespace MyKusto
{
    public sealed record TableDefinition(string Name, IReadOnlyList<ColumnDefinition> Columns)
    {
        public ColumnDefinition? FindColumn(string name) => Columns.FirstOrDefault(c => c.Name == name);
    }

    public sealed record ColumnDefinition(string Name, ScalarType Type);

    public sealed record FunctionDefinition(string Name, IReadOnlyList<ParameterDefinition> Parameters, Func<ReturnTypeContext, DataType?> GetReturnType, bool HasTableInput = false, string? Description = null, Func<FunctionInvocation, ValueTask<object?>>? Implementation = null, bool IsAggregate = false)
    {
        public FunctionDefinition(string Name, IReadOnlyList<ParameterDefinition> Parameters, DataType ReturnType, bool HasTableInput = false, string? Description = null, Func<FunctionInvocation, ValueTask<object?>>? Implementation = null, bool IsAggregate = false)
            : this(Name, Parameters, _ => ReturnType, HasTableInput, Description, Implementation, IsAggregate)
        {
        }

        public Func<ReturnTypeContext, string?>? Validate { get; init; }
        public SqlTranslation? Sql { get; init; }
    }

    public sealed record QueryParameterDefinition(string Name, ScalarType Type, string? Description = null);

    public sealed record ParameterDefinition(string Name, DataType Type, bool IsRequired = true, string? Description = null);

    public sealed record ReturnTypeContext(
        IReadOnlyList<ColumnDefinition>? InputColumns,
        IReadOnlyDictionary<string, ScalarType> ArgumentTypes,
        IReadOnlyDictionary<string, IReadOnlyList<ColumnDefinition>>? TableArguments = null)
    {
        public IReadOnlyList<ColumnDefinition>? GetTableColumns(string name) => TableArguments?.GetValueOrDefault(name);
        public TableType? InputType => InputColumns == null ? null : DataType.Table(InputColumns);
    }
}
