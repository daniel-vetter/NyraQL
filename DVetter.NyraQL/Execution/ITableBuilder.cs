namespace DVetter.NyraQL
{
    /// <summary>First step when defining a table in <see cref="QueryEngineBuilder.AddTable(string, Func{ITableBuilder, ITable})"/>: chooses the kind of source.</summary>
    public interface ITableBuilder
    {
        /// <summary>Chooses an SQL query as the source. Placeholders such as <c>{tenant}</c> are bound from the context at execution time.</summary>
        /// <param name="sql">The query whose result forms the table.</param>
        ISqlTableColumns Sql(string sql);
        /// <summary>Chooses a source that loads the data into memory on every execution.</summary>
        /// <param name="load">Loads the data; <see cref="TableSourceContext.Values"/> contains the context.</param>
        IMemoryTableColumns Load(Func<TableSourceContext, TableStream> load);
        /// <summary>Chooses fixed data as the source. The columns are taken from the data.</summary>
        ITable Data(TableData data);
    }
}
