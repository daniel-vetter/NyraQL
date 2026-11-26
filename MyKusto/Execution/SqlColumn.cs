namespace MyKusto
{
    /// <summary>Eine Spalte einer <see cref="SqlTableSource"/>.</summary>
    public sealed record SqlColumn
    {
        /// <summary>Der Name in der Sprache.</summary>
        public required string Name { get; init; }
        /// <summary>Der Typ der Spalte.</summary>
        public required ScalarType Type { get; init; }
        /// <summary>Der Name im SQL-Ergebnis; <c>null</c> heißt: derselbe wie <see cref="Name"/>.</summary>
        public string? SqlName { get; init; }
        /// <summary>Wie Zeitpunkte gespeichert sind. Standard ist <see cref="DateTimeStorage.Utc"/>.</summary>
        public DateTimeStorage Storage { get; init; } = DateTimeStorage.Utc;
        /// <summary>Die Zeitzone lokaler Zeitpunkte, z. B. <c>Europe/Berlin</c>; genau bei <see cref="DateTimeStorage.LocalTime"/> nötig.</summary>
        public string? TimeZone { get; init; }
    }
}
