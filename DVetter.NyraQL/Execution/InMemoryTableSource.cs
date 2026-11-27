namespace DVetter.NyraQL
{
    /// <summary>A table whose data the application provides in memory on every execution.</summary>
    public sealed class InMemoryTableSource : TableSource
    {
        /// <summary>The columns of the table.</summary>
        public required IReadOnlyList<ColumnDefinition> Columns { get; init; }
        /// <summary>Loads the data; <see cref="TableSourceContext.Values"/> contains the execution context.</summary>
        public required Func<TableSourceContext, TableStream> Load { get; init; }
        /// <inheritdoc/>
        public override IReadOnlyList<ColumnDefinition> Schema => Columns;

        /// <summary>Creates a table with fixed data. The columns are taken from the data.</summary>
        /// <param name="name">The name of the table in the language.</param>
        /// <param name="data">The data returned on every execution.</param>
        public static InMemoryTableSource From(string name, TableData data) => new()
        {
            Name = name,
            Columns = data.Columns,
            Load = _ => data.ToStream(),
        };
    }
}
