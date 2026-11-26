namespace MyKusto
{
    public sealed record TableDefinition(string Name, IReadOnlyList<ColumnDefinition> Columns)
    {
        public ColumnDefinition? FindColumn(string name) => Columns.FirstOrDefault(c => c.Name == name);
    }

    public sealed record ColumnDefinition(string Name, ScalarType Type);

    public sealed record FunctionDefinition
    {
        public required string Name { get; init; }
        public IReadOnlyList<ParameterDefinition> Parameters { get; init; } = [];
        public DataType? ReturnType { get; init; }
        public Func<ReturnTypeContext, DataType?>? ReturnTypeOf { get; init; }
        public bool HasTableInput { get; init; }
        public bool IsAggregate { get; init; }
        public string? Description { get; init; }
        public Func<FunctionInvocation, ValueTask<object?>>? Implementation { get; init; }
        public Func<ReturnTypeContext, string?>? Validate { get; init; }
        public SqlTranslation? Sql { get; init; }

        public DataType? GetReturnType(ReturnTypeContext context) => ReturnTypeOf != null ? ReturnTypeOf(context) : ReturnType;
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
