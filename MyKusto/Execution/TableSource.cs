namespace MyKusto
{
    /// <summary>Eine Tabelle, die eine Engine bereitstellt: entweder <see cref="SqlTableSource"/> oder <see cref="InMemoryTableSource"/>.</summary>
    public closed class TableSource
    {
        /// <summary>Der Name der Tabelle in der Sprache.</summary>
        public required string Name { get; init; }
        /// <summary>Die Spalten der Tabelle mit Name und Typ.</summary>
        public abstract IReadOnlyList<ColumnDefinition> Schema { get; }
    }
}
