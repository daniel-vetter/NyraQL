namespace MyKusto
{
    public sealed record LanguageDiagnostic
    {
        internal LanguageDiagnostic(int start, int length, string message)
        {
            Start = start;
            Length = length;
            Message = message;
        }

        public int Start { get; internal init; }
        public int Length { get; internal init; }
        public string Message { get; internal init; }
    }

    public enum CompletionKind
    {
        Table,
        Column,
        Function,
        Parameter,
        Keyword,
        Operator,
    }

    public sealed record CompletionItem
    {
        internal CompletionItem(string label, CompletionKind kind, string? detail, string? documentation, string insertText, bool isSnippet, int start, int length)
        {
            Label = label;
            Kind = kind;
            Detail = detail;
            Documentation = documentation;
            InsertText = insertText;
            IsSnippet = isSnippet;
            Start = start;
            Length = length;
        }

        public string Label { get; internal init; }
        public CompletionKind Kind { get; internal init; }
        public string? Detail { get; internal init; }
        public string? Documentation { get; internal init; }
        public string InsertText { get; internal init; }
        public bool IsSnippet { get; internal init; }
        public int Start { get; internal init; }
        public int Length { get; internal init; }
    }

    public sealed record HoverInfo
    {
        internal HoverInfo(int start, int length, string markdown)
        {
            Start = start;
            Length = length;
            Markdown = markdown;
        }

        public int Start { get; internal init; }
        public int Length { get; internal init; }
        public string Markdown { get; internal init; }
    }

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

    public sealed record SemanticToken
    {
        internal SemanticToken(int start, int length, SemanticTokenKind kind)
        {
            Start = start;
            Length = length;
            Kind = kind;
        }

        public int Start { get; internal init; }
        public int Length { get; internal init; }
        public SemanticTokenKind Kind { get; internal init; }
    }

    public sealed record SignatureHelpInfo
    {
        internal SignatureHelpInfo(string label, string? documentation, IReadOnlyList<SignatureParameter> parameters, int activeParameter)
        {
            Label = label;
            Documentation = documentation;
            Parameters = parameters;
            ActiveParameter = activeParameter;
        }

        public string Label { get; internal init; }
        public string? Documentation { get; internal init; }
        public IReadOnlyList<SignatureParameter> Parameters { get; internal init; }
        public int ActiveParameter { get; internal init; }
    }

    public sealed record SignatureParameter
    {
        internal SignatureParameter(string label, string? documentation)
        {
            Label = label;
            Documentation = documentation;
        }

        public string Label { get; internal init; }
        public string? Documentation { get; internal init; }
    }
}
