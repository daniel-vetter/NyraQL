using DVetter.NyraQL;

namespace DVetter.NyraQL.Playground
{
    public sealed record SourceLoad
    {
        public required string Table { get; init; }
        public required string Request { get; init; }
        public required IReadOnlyList<string> Columns { get; init; }
        public required IReadOnlyList<SourceFilter> Filters { get; init; }
        public required int Rows { get; init; }
    }
}
