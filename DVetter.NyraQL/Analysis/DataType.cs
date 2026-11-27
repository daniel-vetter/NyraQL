namespace DVetter.NyraQL
{
    /// <summary>A type of the language. The types are available as static fields, such as <see cref="String"/> or <see cref="Decimal"/>.</summary>
    public closed class DataType
    {
        /// <summary>A value of any type, for example when the type is not known.</summary>
        public static readonly AnyType Any = new();
        /// <summary>String.</summary>
        public static readonly StringType String = new();
        /// <summary>Integer (64-bit).</summary>
        public static readonly LongType Long = new();
        /// <summary>Floating-point number.</summary>
        public static readonly RealType Real = new();
        /// <summary>Decimal number.</summary>
        public static readonly DecimalType Decimal = new();
        /// <summary>Boolean.</summary>
        public static readonly BoolType Bool = new();
        /// <summary>Point in time.</summary>
        public static readonly DateTimeType DateTime = new();
        /// <summary>Timespan.</summary>
        public static readonly TimeSpanType TimeSpan = new();
        /// <summary>A table with any columns, for example for function parameters.</summary>
        public static readonly TableType AnyTable = new(null);
        /// <summary>A table with fixed columns, for example for function parameters that require these columns.</summary>
        public static TableType Table(IReadOnlyList<ColumnDefinition> columns) => new(columns);
        /// <summary>A custom result type unknown to the language. Values of this type can only be passed to parameters of the same type.</summary>
        public static OpaqueType Opaque(string name) => new(name);
        /// <summary>The name of the type as the language displays it.</summary>
        public abstract string Name { get; }
        /// <inheritdoc/>
        public override string ToString() => Name;
    }

    /// <summary>A scalar type, that is, a single value rather than a table.</summary>
    public closed class ScalarType : DataType
    {
    }

    /// <summary>The type of a value of any type.</summary>
    public sealed class AnyType : ScalarType
    {
        internal AnyType()
        {
        }

        /// <inheritdoc/>
        public override string Name => "any";
    }

    /// <summary>The type for strings.</summary>
    public sealed class StringType : ScalarType
    {
        internal StringType()
        {
        }

        /// <inheritdoc/>
        public override string Name => "string";
    }

    /// <summary>The type for integers (64-bit).</summary>
    public sealed class LongType : ScalarType
    {
        internal LongType()
        {
        }

        /// <inheritdoc/>
        public override string Name => "long";
    }

    /// <summary>The type for floating-point numbers.</summary>
    public sealed class RealType : ScalarType
    {
        internal RealType()
        {
        }

        /// <inheritdoc/>
        public override string Name => "real";
    }

    /// <summary>The type for decimal numbers.</summary>
    public sealed class DecimalType : ScalarType
    {
        internal DecimalType()
        {
        }

        /// <inheritdoc/>
        public override string Name => "decimal";
    }

    /// <summary>The type for Booleans.</summary>
    public sealed class BoolType : ScalarType
    {
        internal BoolType()
        {
        }

        /// <inheritdoc/>
        public override string Name => "bool";
    }

    /// <summary>The type for points in time.</summary>
    public sealed class DateTimeType : ScalarType
    {
        internal DateTimeType()
        {
        }

        /// <inheritdoc/>
        public override string Name => "datetime";
    }

    /// <summary>The type for timespans.</summary>
    public sealed class TimeSpanType : ScalarType
    {
        internal TimeSpanType()
        {
        }

        /// <inheritdoc/>
        public override string Name => "timespan";
    }

    /// <summary>The type of a table.</summary>
    public sealed class TableType : DataType
    {
        internal TableType(IReadOnlyList<ColumnDefinition>? columns)
        {
            Columns = columns;
        }

        /// <summary>The required columns; <c>null</c> for a table with any columns.</summary>
        public IReadOnlyList<ColumnDefinition>? Columns { get; }
        /// <inheritdoc/>
        public override string Name => "table";
    }

    /// <summary>A custom result type, created with <see cref="DataType.Opaque"/>.</summary>
    public sealed class OpaqueType : DataType
    {
        internal OpaqueType(string name)
        {
            OpaqueName = name;
        }

        /// <summary>The name of the type.</summary>
        public string OpaqueName { get; }
        /// <inheritdoc/>
        public override string Name => OpaqueName;
    }
}
