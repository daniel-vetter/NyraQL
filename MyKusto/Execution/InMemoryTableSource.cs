namespace MyKusto
{
    /// <summary>Eine Tabelle, deren Daten die Anwendung bei jeder Ausführung im Speicher bereitstellt.</summary>
    public sealed class InMemoryTableSource : TableSource
    {
        /// <summary>Die Spalten der Tabelle.</summary>
        public required IReadOnlyList<ColumnDefinition> Columns { get; init; }
        /// <summary>Lädt die Daten; <see cref="TableSourceContext.Values"/> enthält den Kontext der Ausführung.</summary>
        public required Func<TableSourceContext, TableStream> Load { get; init; }
        /// <inheritdoc/>
        public override IReadOnlyList<ColumnDefinition> Schema => Columns;

        /// <summary>Erzeugt eine Tabelle mit festen Daten. Die Spalten kommen aus den Daten.</summary>
        /// <param name="name">Der Name der Tabelle in der Sprache.</param>
        /// <param name="data">Die Daten, die bei jeder Ausführung geliefert werden.</param>
        public static InMemoryTableSource From(string name, TableData data) => new()
        {
            Name = name,
            Columns = data.Columns,
            Load = _ => data.ToStream(),
        };
    }
}
