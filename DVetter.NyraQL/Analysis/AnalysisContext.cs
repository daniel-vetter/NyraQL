namespace DVetter.NyraQL
{
    /// <summary>A parsed script with its language model, as checks and analyzers receive it.</summary>
    /// <param name="Document">The syntax tree.</param>
    /// <param name="Index">The index over the syntax tree, for example for parents and positions of nodes.</param>
    /// <param name="Model">The language model with tables, functions and parameters.</param>
    public sealed record AnalysisContext(DocumentNode Document, SyntaxIndex Index, LanguageModel Model);
}
