namespace DVetter.NyraQL
{
    /// <summary>An error that a check reports at a node of the syntax tree, for example from an analyzer added with <see cref="QueryEngineBuilder.AddAnalyzer"/>.</summary>
    /// <param name="Node">The node at which the error is marked.</param>
    /// <param name="Message">The message for the user.</param>
    public sealed record Diagnostic(SyntaxNode Node, string Message);
}
