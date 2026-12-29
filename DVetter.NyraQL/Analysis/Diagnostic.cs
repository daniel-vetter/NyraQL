namespace DVetter.NyraQL
{
    /// <summary>An error or warning that a check reports at a node of the syntax tree, for example from an analyzer added with <see cref="QueryEngineBuilder.AddAnalyzer"/>.</summary>
    /// <param name="Node">The node at which it is marked.</param>
    /// <param name="Message">The message for the user.</param>
    public sealed record Diagnostic(SyntaxNode Node, string Message);
}
