namespace MyKusto
{
    public sealed record SqlColumn(string Name, ScalarType Type)
    {
        public string? SqlName { get; init; }
        public DateTimeStorage Storage { get; init; } = DateTimeStorage.Utc;
        public string? TimeZone { get; init; }
    }
}
