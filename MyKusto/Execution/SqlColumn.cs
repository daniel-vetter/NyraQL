namespace MyKusto
{
    public sealed record SqlColumn
    {
        public required string Name { get; init; }
        public required ScalarType Type { get; init; }
        public string? SqlName { get; init; }
        public DateTimeStorage Storage { get; init; } = DateTimeStorage.Utc;
        public string? TimeZone { get; init; }
    }
}
