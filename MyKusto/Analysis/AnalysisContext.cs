namespace MyKusto
{
    public sealed record AnalysisContext(DocumentNode Document, SyntaxIndex Index, FunctionCatalog Functions);
}
