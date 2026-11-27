namespace DVetter.NyraQL
{
    /// <summary>Columns of an SQL table in the table builder.</summary>
    public interface ISqlTableColumns : ITable
    {
        /// <summary>Defines a column.</summary>
        /// <param name="name">The name in the language.</param>
        /// <param name="type">The type of the column.</param>
        /// <param name="sqlName">The name in the SQL result; if omitted, the same as <paramref name="name"/>.</param>
        /// <param name="storage">How datetimes are stored in the database.</param>
        /// <param name="timeZone">The time zone of local datetimes; required exactly for <see cref="DateTimeStorage.LocalTime"/>.</param>
        /// <exception cref="ArgumentException">A column with this name is already defined.</exception>
        ISqlTableColumns Column(string name, ScalarType type, string? sqlName = null, DateTimeStorage storage = DateTimeStorage.Utc, string? timeZone = null);
    }
}
