namespace MyKusto
{
    /// <summary>Ein Typ der Sprache. Die Typen stehen als statische Felder bereit, etwa <see cref="String"/> oder <see cref="Decimal"/>.</summary>
    public closed class DataType
    {
        /// <summary>Ein Wert beliebigen Typs, etwa wenn der Typ nicht feststeht.</summary>
        public static readonly AnyType Any = new();
        /// <summary>Text.</summary>
        public static readonly StringType String = new();
        /// <summary>Ganze Zahl (64 Bit).</summary>
        public static readonly LongType Long = new();
        /// <summary>Gleitkommazahl.</summary>
        public static readonly RealType Real = new();
        /// <summary>Dezimalzahl.</summary>
        public static readonly DecimalType Decimal = new();
        /// <summary>Wahrheitswert.</summary>
        public static readonly BoolType Bool = new();
        /// <summary>Zeitpunkt.</summary>
        public static readonly DateTimeType DateTime = new();
        /// <summary>Zeitspanne.</summary>
        public static readonly TimeSpanType TimeSpan = new();
        /// <summary>Eine Tabelle mit beliebigen Spalten, etwa für Funktionsparameter.</summary>
        public static readonly TableType AnyTable = new(null);
        /// <summary>Eine Tabelle mit festen Spalten, etwa für Funktionsparameter, die diese Spalten verlangen.</summary>
        public static TableType Table(IReadOnlyList<ColumnDefinition> columns) => new(columns);
        /// <summary>Ein eigener Ergebnistyp, den die Sprache nicht kennt. Werte dieses Typs lassen sich nur an Parameter desselben Typs übergeben.</summary>
        public static OpaqueType Opaque(string name) => new(name);
        /// <summary>Der Name des Typs, wie ihn die Sprache anzeigt.</summary>
        public abstract string Name { get; }
        /// <inheritdoc/>
        public override string ToString() => Name;
    }

    /// <summary>Ein skalarer Typ, also ein einzelner Wert statt einer Tabelle.</summary>
    public closed class ScalarType : DataType
    {
    }

    /// <summary>Der Typ eines Werts beliebigen Typs.</summary>
    public sealed class AnyType : ScalarType
    {
        internal AnyType()
        {
        }

        /// <inheritdoc/>
        public override string Name => "any";
    }

    /// <summary>Der Typ für Text.</summary>
    public sealed class StringType : ScalarType
    {
        internal StringType()
        {
        }

        /// <inheritdoc/>
        public override string Name => "string";
    }

    /// <summary>Der Typ für ganze Zahlen (64 Bit).</summary>
    public sealed class LongType : ScalarType
    {
        internal LongType()
        {
        }

        /// <inheritdoc/>
        public override string Name => "long";
    }

    /// <summary>Der Typ für Gleitkommazahlen.</summary>
    public sealed class RealType : ScalarType
    {
        internal RealType()
        {
        }

        /// <inheritdoc/>
        public override string Name => "real";
    }

    /// <summary>Der Typ für Dezimalzahlen.</summary>
    public sealed class DecimalType : ScalarType
    {
        internal DecimalType()
        {
        }

        /// <inheritdoc/>
        public override string Name => "decimal";
    }

    /// <summary>Der Typ für Wahrheitswerte.</summary>
    public sealed class BoolType : ScalarType
    {
        internal BoolType()
        {
        }

        /// <inheritdoc/>
        public override string Name => "bool";
    }

    /// <summary>Der Typ für Zeitpunkte.</summary>
    public sealed class DateTimeType : ScalarType
    {
        internal DateTimeType()
        {
        }

        /// <inheritdoc/>
        public override string Name => "datetime";
    }

    /// <summary>Der Typ für Zeitspannen.</summary>
    public sealed class TimeSpanType : ScalarType
    {
        internal TimeSpanType()
        {
        }

        /// <inheritdoc/>
        public override string Name => "timespan";
    }

    /// <summary>Der Typ einer Tabelle.</summary>
    public sealed class TableType : DataType
    {
        internal TableType(IReadOnlyList<ColumnDefinition>? columns)
        {
            Columns = columns;
        }

        /// <summary>Die verlangten Spalten; <c>null</c> für eine Tabelle mit beliebigen Spalten.</summary>
        public IReadOnlyList<ColumnDefinition>? Columns { get; }
        /// <inheritdoc/>
        public override string Name => "table";
    }

    /// <summary>Ein eigener Ergebnistyp, erzeugt mit <see cref="DataType.Opaque"/>.</summary>
    public sealed class OpaqueType : DataType
    {
        internal OpaqueType(string name)
        {
            OpaqueName = name;
        }

        /// <summary>Der Name des Typs.</summary>
        public string OpaqueName { get; }
        /// <inheritdoc/>
        public override string Name => OpaqueName;
    }
}
