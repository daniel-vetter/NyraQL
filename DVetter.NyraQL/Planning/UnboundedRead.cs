namespace DVetter.NyraQL
{
    internal sealed record UnboundedRead(TableDefinition Table, SyntaxNode? Cause);
}
