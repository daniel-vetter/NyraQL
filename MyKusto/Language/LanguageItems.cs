namespace MyKusto
{
    public sealed record LanguageDiagnostic(int Start, int Length, string Message);

    public enum CompletionKind
    {
        Table,
        Column,
        Function,
        Parameter,
        Keyword,
        Operator,
    }

    public sealed record CompletionItem(string Label, CompletionKind Kind, string? Detail, string? Documentation, string InsertText, bool IsSnippet, int Start, int Length);

    public sealed record HoverInfo(int Start, int Length, string Markdown);

    public enum SemanticTokenKind
    {
        Table,
        Column,
        Function,
        Parameter,
        Keyword,
        Operator,
        String,
        Number,
        Comment,
    }

    public sealed record SemanticToken(int Start, int Length, SemanticTokenKind Kind);

    public sealed record SignatureHelpInfo(string Label, string? Documentation, IReadOnlyList<SignatureParameter> Parameters, int ActiveParameter);

    public sealed record SignatureParameter(string Label, string? Documentation);
}
