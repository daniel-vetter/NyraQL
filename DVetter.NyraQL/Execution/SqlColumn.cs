namespace DVetter.NyraQL
{
    /// <summary>A column of a <see cref="SqlTableSource"/>.</summary>
    public sealed record SqlColumn
    {
        /// <summary>The name in the language.</summary>
        public required string Name { get; init; }
        /// <summary>The type of the column.</summary>
        public required ScalarType Type { get; init; }
        /// <summary>The name in the SQL result; <c>null</c> means the same as <see cref="Name"/>.</summary>
        public string? SqlName { get; init; }
        /// <summary>How datetimes are stored. The default is <see cref="DateTimeStorage.Utc"/>.</summary>
        public DateTimeStorage Storage { get; init; } = DateTimeStorage.Utc;
        /// <summary>The time zone of local datetimes, e.g. <c>Europe/Berlin</c>; required exactly for <see cref="DateTimeStorage.LocalTime"/>.</summary>
        public string? TimeZone { get; init; }
    }
}
