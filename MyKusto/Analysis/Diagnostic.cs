namespace MyKusto
{
    /// <summary>Ein Fehler, den eine Prüfung an einem Knoten des Syntaxbaums meldet, etwa aus einem Analyzer von <see cref="QueryEngineBuilder.AddAnalyzer"/>.</summary>
    /// <param name="Node">Der Knoten, an dem der Fehler markiert wird.</param>
    /// <param name="Message">Die Meldung für den Nutzer.</param>
    public sealed record Diagnostic(SyntaxNode Node, string Message);
}
