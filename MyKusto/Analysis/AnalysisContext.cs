namespace MyKusto
{
    /// <summary>Ein geparstes Skript mit seinem Sprachmodell, wie es Prüfungen und Analyzer bekommen.</summary>
    /// <param name="Document">Der Syntaxbaum.</param>
    /// <param name="Index">Der Index über den Syntaxbaum, etwa für Eltern und Positionen von Knoten.</param>
    /// <param name="Model">Das Sprachmodell mit Tabellen, Funktionen und Parametern.</param>
    public sealed record AnalysisContext(DocumentNode Document, SyntaxIndex Index, LanguageModel Model);
}
