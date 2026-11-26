namespace MyKusto
{
    public closed class DataType
    {
        public static readonly ScalarDataType String = new(ScalarType.String);
        public static readonly ScalarDataType Long = new(ScalarType.Long);
        public static readonly ScalarDataType Real = new(ScalarType.Real);
        public static readonly ScalarDataType Decimal = new(ScalarType.Decimal);
        public static readonly ScalarDataType Bool = new(ScalarType.Bool);
        public static readonly ScalarDataType DateTime = new(ScalarType.DateTime);
        public static readonly ScalarDataType TimeSpan = new(ScalarType.TimeSpan);
        public static TableDataType Table(IReadOnlyList<ColumnDefinition> columns) => new(columns);
        public static OpaqueDataType Opaque(string name) => new(name);
    }

    public sealed class ScalarDataType(ScalarType type) : DataType
    {
        public ScalarType Type { get; } = type;
    }

    public sealed class TableDataType(IReadOnlyList<ColumnDefinition> columns) : DataType
    {
        public IReadOnlyList<ColumnDefinition> Columns { get; } = columns;
    }

    public sealed class OpaqueDataType(string name) : DataType
    {
        public string Name { get; } = name;
    }
}
