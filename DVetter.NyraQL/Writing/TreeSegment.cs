namespace DVetter.NyraQL
{
    public enum TreeSegmentKind
    {
        Punctuation,
        NodeName,
        Token,
        Error,
    }

    public sealed record TreeSegment(string Text, TreeSegmentKind Kind);
}
