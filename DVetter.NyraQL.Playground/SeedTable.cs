using DVetter.NyraQL;

namespace DVetter.NyraQL.Playground
{
    public sealed record SeedTable
    {
        public required string SqlName { get; init; }
        public required IReadOnlyList<string> SqlColumns { get; init; }
        public required TableData Data { get; init; }
    }
}
