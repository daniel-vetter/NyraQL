namespace DVetter.NyraQL
{
    /// <summary>A table in the language model.</summary>
    /// <param name="Name">The name in the language.</param>
    /// <param name="Columns">The columns.</param>
    public sealed record TableDefinition(string Name, IReadOnlyList<ColumnDefinition> Columns)
    {
        /// <summary>Returns the column with this name, or <c>null</c>.</summary>
        public ColumnDefinition? FindColumn(string name) => Columns.FirstOrDefault(c => c.Name == name);
    }

    /// <summary>A column with name and type.</summary>
    /// <param name="Name">The name in the language.</param>
    /// <param name="Type">The type of the values.</param>
    public sealed record ColumnDefinition(string Name, ScalarType Type);

    /// <summary>Describes a function of the language: parameters, return type, C# implementation and optional SQL translation. Can be created directly or with the <see cref="FunctionBuilder"/>.</summary>
    public sealed record FunctionDefinition
    {
        /// <summary>The name in the language.</summary>
        public required string Name { get; init; }
        /// <summary>The parameters in signature order.</summary>
        public IReadOnlyList<ParameterDefinition> Parameters { get; init; } = [];
        /// <summary>The fixed return type; <c>null</c> if <see cref="ReturnTypeOf"/> determines it.</summary>
        public DataType? ReturnType { get; init; }
        /// <summary>Determines the return type depending on the call; a <c>null</c> result means an invalid call.</summary>
        public Func<ReturnTypeContext, DataType?>? ReturnTypeOf { get; init; }
        /// <summary>Whether the function follows a <c>|</c> and receives the table before it as input.</summary>
        public bool HasTableInput { get; init; }
        /// <summary>Whether this is an aggregation, such as <c>count</c> or <c>sum</c>. Aggregations need no implementation and cannot be replaced.</summary>
        public bool IsAggregate { get; init; }
        /// <summary>The text for hover and completion.</summary>
        public string? Description { get; init; }
        /// <summary>The C# implementation.</summary>
        public Func<FunctionInvocation, ValueTask<object?>>? Implementation { get; init; }
        /// <summary>Custom validation while typing; returns an error message or <c>null</c>.</summary>
        public Func<ReturnTypeContext, string?>? Validate { get; init; }
        /// <summary>The optional translation to SQL. Without it, the part of the query using this function runs in memory.</summary>
        public SqlTranslation? Sql { get; init; }

        /// <summary>Returns the return type for a call, from <see cref="ReturnTypeOf"/> or otherwise <see cref="ReturnType"/>.</summary>
        public DataType? GetReturnType(ReturnTypeContext context) => ReturnTypeOf != null ? ReturnTypeOf(context) : ReturnType;
    }

    /// <summary>A parameter that scripts use as <c>@name</c>.</summary>
    /// <param name="Name">The name without <c>@</c>.</param>
    /// <param name="Type">The type of the value.</param>
    /// <param name="Description">Text for hover and completion.</param>
    public sealed record QueryParameterDefinition(string Name, ScalarType Type, string? Description = null);

    /// <summary>A parameter of a function.</summary>
    /// <param name="Name">The name by which the argument is passed.</param>
    /// <param name="Type">The type; besides scalar types also tables or an <see cref="OpaqueType"/>.</param>
    /// <param name="IsRequired">Whether the argument must be given.</param>
    /// <param name="Description">Text for signature help.</param>
    public sealed record ParameterDefinition(string Name, DataType Type, bool IsRequired = true, string? Description = null);

    /// <summary>A function call as seen by the return type and validation of a <see cref="FunctionDefinition"/>.</summary>
    /// <param name="InputColumns">The columns of the table before <c>|</c>; <c>null</c> without a table as input.</param>
    /// <param name="ArgumentTypes">The types of the scalar arguments by parameter name.</param>
    /// <param name="TableArguments">The columns of the table arguments by parameter name.</param>
    public sealed record ReturnTypeContext(
        IReadOnlyList<ColumnDefinition>? InputColumns,
        IReadOnlyDictionary<string, ScalarType> ArgumentTypes,
        IReadOnlyDictionary<string, IReadOnlyList<ColumnDefinition>>? TableArguments = null)
    {
        /// <summary>Returns the columns of the table argument with this name, or <c>null</c>.</summary>
        public IReadOnlyList<ColumnDefinition>? GetTableColumns(string name) => TableArguments?.GetValueOrDefault(name);
        /// <summary>The type of the table before <c>|</c>; <c>null</c> without a table as input.</summary>
        public TableType? InputType => InputColumns == null ? null : DataType.Table(InputColumns);
    }
}
