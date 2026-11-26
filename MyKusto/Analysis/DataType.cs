namespace MyKusto
{
    public closed class DataType
    {
        public static readonly AnyType Any = new();
        public static readonly StringType String = new();
        public static readonly LongType Long = new();
        public static readonly RealType Real = new();
        public static readonly DecimalType Decimal = new();
        public static readonly BoolType Bool = new();
        public static readonly DateTimeType DateTime = new();
        public static readonly TimeSpanType TimeSpan = new();
        public static readonly TableType AnyTable = new(null);
        public static TableType Table(IReadOnlyList<ColumnDefinition> columns) => new(columns);
        public static OpaqueType Opaque(string name) => new(name);
        public abstract string Name { get; }
        public override string ToString() => Name;
    }

    public closed class ScalarType : DataType
    {
    }

    public sealed class AnyType : ScalarType
    {
        internal AnyType()
        {
        }

        public override string Name => "any";
    }

    public sealed class StringType : ScalarType
    {
        internal StringType()
        {
        }

        public override string Name => "string";
    }

    public sealed class LongType : ScalarType
    {
        internal LongType()
        {
        }

        public override string Name => "long";
    }

    public sealed class RealType : ScalarType
    {
        internal RealType()
        {
        }

        public override string Name => "real";
    }

    public sealed class DecimalType : ScalarType
    {
        internal DecimalType()
        {
        }

        public override string Name => "decimal";
    }

    public sealed class BoolType : ScalarType
    {
        internal BoolType()
        {
        }

        public override string Name => "bool";
    }

    public sealed class DateTimeType : ScalarType
    {
        internal DateTimeType()
        {
        }

        public override string Name => "datetime";
    }

    public sealed class TimeSpanType : ScalarType
    {
        internal TimeSpanType()
        {
        }

        public override string Name => "timespan";
    }

    public sealed class TableType : DataType
    {
        internal TableType(IReadOnlyList<ColumnDefinition>? columns)
        {
            Columns = columns;
        }

        public IReadOnlyList<ColumnDefinition>? Columns { get; }
        public override string Name => "table";
    }

    public sealed class OpaqueType : DataType
    {
        internal OpaqueType(string name)
        {
            OpaqueName = name;
        }

        public string OpaqueName { get; }
        public override string Name => OpaqueName;
    }
}
