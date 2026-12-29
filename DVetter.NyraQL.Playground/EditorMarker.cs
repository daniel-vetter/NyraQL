namespace DVetter.NyraQL.Playground
{
    public sealed record EditorMarker
    {
        public required int Start { get; init; }
        public required int Length { get; init; }
        public required string Message { get; init; }
        public bool IsWarning { get; init; }
    }
}
