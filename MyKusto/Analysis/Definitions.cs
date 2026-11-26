namespace MyKusto
{
    /// <summary>Eine Tabelle im Sprachmodell.</summary>
    /// <param name="Name">Der Name in der Sprache.</param>
    /// <param name="Columns">Die Spalten.</param>
    public sealed record TableDefinition(string Name, IReadOnlyList<ColumnDefinition> Columns)
    {
        /// <summary>Liefert die Spalte mit diesem Namen oder <c>null</c>.</summary>
        public ColumnDefinition? FindColumn(string name) => Columns.FirstOrDefault(c => c.Name == name);
    }

    /// <summary>Eine Spalte mit Name und Typ.</summary>
    /// <param name="Name">Der Name in der Sprache.</param>
    /// <param name="Type">Der Typ der Werte.</param>
    public sealed record ColumnDefinition(string Name, ScalarType Type);

    /// <summary>Beschreibt eine Funktion der Sprache: Parameter, Rückgabetyp, C#-Implementierung und optionale SQL-Übersetzung. Lässt sich direkt oder mit dem <see cref="FunctionBuilder"/> anlegen.</summary>
    public sealed record FunctionDefinition
    {
        /// <summary>Der Name in der Sprache.</summary>
        public required string Name { get; init; }
        /// <summary>Die Parameter in der Reihenfolge der Signatur.</summary>
        public IReadOnlyList<ParameterDefinition> Parameters { get; init; } = [];
        /// <summary>Der feste Rückgabetyp; <c>null</c>, wenn <see cref="ReturnTypeOf"/> ihn bestimmt.</summary>
        public DataType? ReturnType { get; init; }
        /// <summary>Bestimmt den Rückgabetyp abhängig vom Aufruf; <c>null</c> als Ergebnis bedeutet einen ungültigen Aufruf.</summary>
        public Func<ReturnTypeContext, DataType?>? ReturnTypeOf { get; init; }
        /// <summary>Ob die Funktion hinter <c>|</c> steht und die Tabelle davor als Eingabe bekommt.</summary>
        public bool HasTableInput { get; init; }
        /// <summary>Ob es eine Aggregation ist, etwa <c>count</c> oder <c>sum</c>. Aggregationen brauchen keine Implementierung und lassen sich nicht ersetzen.</summary>
        public bool IsAggregate { get; init; }
        /// <summary>Der Text für Hover und Vervollständigung.</summary>
        public string? Description { get; init; }
        /// <summary>Die C#-Implementierung.</summary>
        public Func<FunctionInvocation, ValueTask<object?>>? Implementation { get; init; }
        /// <summary>Eigene Prüfung beim Schreiben; liefert eine Fehlermeldung oder <c>null</c>.</summary>
        public Func<ReturnTypeContext, string?>? Validate { get; init; }
        /// <summary>Die optionale Übersetzung nach SQL. Ohne sie läuft der Teil der Abfrage mit dieser Funktion im Speicher.</summary>
        public SqlTranslation? Sql { get; init; }

        /// <summary>Liefert den Rückgabetyp für einen Aufruf, aus <see cref="ReturnTypeOf"/> oder sonst <see cref="ReturnType"/>.</summary>
        public DataType? GetReturnType(ReturnTypeContext context) => ReturnTypeOf != null ? ReturnTypeOf(context) : ReturnType;
    }

    /// <summary>Ein Parameter, den Skripte als <c>@name</c> verwenden.</summary>
    /// <param name="Name">Der Name ohne <c>@</c>.</param>
    /// <param name="Type">Der Typ des Werts.</param>
    /// <param name="Description">Text für Hover und Vervollständigung.</param>
    public sealed record QueryParameterDefinition(string Name, ScalarType Type, string? Description = null);

    /// <summary>Ein Parameter einer Funktion.</summary>
    /// <param name="Name">Der Name, über den das Argument übergeben wird.</param>
    /// <param name="Type">Der Typ; neben skalaren Typen auch Tabellen oder ein <see cref="OpaqueType"/>.</param>
    /// <param name="IsRequired">Ob das Argument angegeben werden muss.</param>
    /// <param name="Description">Text für die Signaturhilfe.</param>
    public sealed record ParameterDefinition(string Name, DataType Type, bool IsRequired = true, string? Description = null);

    /// <summary>Ein Funktionsaufruf, wie ihn Rückgabetyp und Prüfung einer <see cref="FunctionDefinition"/> sehen.</summary>
    /// <param name="InputColumns">Die Spalten der Tabelle vor <c>|</c>; <c>null</c> ohne Tabelle als Eingabe.</param>
    /// <param name="ArgumentTypes">Die Typen der skalaren Argumente nach Parametername.</param>
    /// <param name="TableArguments">Die Spalten der Tabellen-Argumente nach Parametername.</param>
    public sealed record ReturnTypeContext(
        IReadOnlyList<ColumnDefinition>? InputColumns,
        IReadOnlyDictionary<string, ScalarType> ArgumentTypes,
        IReadOnlyDictionary<string, IReadOnlyList<ColumnDefinition>>? TableArguments = null)
    {
        /// <summary>Liefert die Spalten des Tabellen-Arguments mit diesem Namen oder <c>null</c>.</summary>
        public IReadOnlyList<ColumnDefinition>? GetTableColumns(string name) => TableArguments?.GetValueOrDefault(name);
        /// <summary>Der Typ der Tabelle vor <c>|</c>; <c>null</c> ohne Tabelle als Eingabe.</summary>
        public TableType? InputType => InputColumns == null ? null : DataType.Table(InputColumns);
    }
}
