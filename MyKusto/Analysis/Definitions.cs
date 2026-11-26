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
    }

    public sealed record QueryParameterDefinition(string Name, ScalarType Type, string? Description = null);

    public sealed record ParameterDefinition(string Name, ScalarType Type, bool IsRequired = true, string? Description = null, bool IsTable = false, OpaqueDataType? ResultType = null)
    {
        public static ParameterDefinition Table(string name, bool isRequired = true, string? description = null) =>
            new(name, ScalarType.Unknown, isRequired, description, IsTable: true);

        public static ParameterDefinition Of(string name, OpaqueDataType type, bool isRequired = true, string? description = null) =>
            new(name, ScalarType.Unknown, isRequired, description, ResultType: type);
    }

    public sealed record ReturnTypeContext(
        IReadOnlyList<ColumnDefinition>? InputColumns,
        IReadOnlyDictionary<string, ScalarType> ArgumentTypes,
        IReadOnlyDictionary<string, IReadOnlyList<ColumnDefinition>>? TableArguments = null)
    {
        public IReadOnlyList<ColumnDefinition>? GetTableColumns(string name) => TableArguments?.GetValueOrDefault(name);
        public TableDataType? InputType => InputColumns == null ? null : DataType.Table(InputColumns);
    }
}
