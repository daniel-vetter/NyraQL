namespace MyKusto
{
    /// <summary>Spalten einer SQL-Tabelle im Tabellen-Builder.</summary>
    public interface ISqlTableColumns : ITable
    {
        /// <summary>Legt eine Spalte an.</summary>
        /// <param name="name">Der Name in der Sprache.</param>
        /// <param name="type">Der Typ der Spalte.</param>
        /// <param name="sqlName">Der Name im SQL-Ergebnis; ohne Angabe derselbe wie <paramref name="name"/>.</param>
        /// <param name="storage">Wie Zeitpunkte in der Datenbank gespeichert sind.</param>
        /// <param name="timeZone">Die Zeitzone lokaler Zeitpunkte; genau bei <see cref="DateTimeStorage.LocalTime"/> nötig.</param>
        /// <exception cref="ArgumentException">Eine Spalte mit diesem Namen ist bereits definiert.</exception>
        ISqlTableColumns Column(string name, ScalarType type, string? sqlName = null, DateTimeStorage storage = DateTimeStorage.Utc, string? timeZone = null);
    }
}
