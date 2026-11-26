namespace MyKusto
{
    /// <summary>Erster Schritt beim Anlegen einer Tabelle in <see cref="QueryEngineBuilder.AddTable(string, Func{ITableBuilder, ITable})"/>: wählt die Art der Quelle.</summary>
    public interface ITableBuilder
    {
        /// <summary>Wählt eine SQL-Abfrage als Quelle. Platzhalter wie <c>{tenant}</c> werden beim Ausführen aus dem Kontext gebunden.</summary>
        /// <param name="sql">Die Abfrage, deren Ergebnis die Tabelle bildet.</param>
        ISqlTableColumns Sql(string sql);
        /// <summary>Wählt eine Quelle, die die Daten bei jeder Ausführung im Speicher lädt.</summary>
        /// <param name="load">Lädt die Daten; <see cref="TableSourceContext.Values"/> enthält den Kontext.</param>
        IMemoryTableColumns Load(Func<TableSourceContext, TableStream> load);
        /// <summary>Wählt feste Daten als Quelle. Die Spalten kommen aus den Daten.</summary>
        ITable Data(TableData data);
    }
}
