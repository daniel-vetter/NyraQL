namespace DVetter.NyraQL
{
    /// <summary>An error or warning in the script, for marking in the editor.</summary>
    public sealed record LanguageDiagnostic
    {
        internal LanguageDiagnostic(int start, int length, string message)
        {
            Start = start;
            Length = length;
            Message = message;
        }

        /// <summary>The start position in the source code.</summary>
        public int Start { get; internal init; }
        /// <summary>The length of the marked range.</summary>
        public int Length { get; internal init; }
        /// <summary>The message.</summary>
        public string Message { get; internal init; }
    }

    /// <summary>The kind of a completion suggestion.</summary>
    public enum CompletionKind
    {
        /// <summary>A table.</summary>
        Table,
        /// <summary>A column.</summary>
        Column,
        /// <summary>A function.</summary>
        Function,
        /// <summary>A parameter with <c>@</c>, a parameter name of a function or a value named with <c>let</c>.</summary>
        Parameter,
        /// <summary>A keyword.</summary>
        Keyword,
        /// <summary>An operator.</summary>
        Operator,
    }

    /// <summary>A completion suggestion.</summary>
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

        /// <summary>The displayed text.</summary>
        public string Label { get; internal init; }
        /// <summary>The kind of suggestion.</summary>
        public CompletionKind Kind { get; internal init; }
        /// <summary>Short additional information, such as a signature or a type.</summary>
        public string? Detail { get; internal init; }
        /// <summary>The description.</summary>
        public string? Documentation { get; internal init; }
        /// <summary>The text to insert.</summary>
        public string InsertText { get; internal init; }
        /// <summary>Whether <see cref="InsertText"/> is a snippet with placeholders such as <c>${1}</c>.</summary>
        public bool IsSnippet { get; internal init; }
        /// <summary>The start position of the range to replace.</summary>
        public int Start { get; internal init; }
        /// <summary>The length of the range to replace.</summary>
        public int Length { get; internal init; }
    }

    /// <summary>The hover text for a position in the script.</summary>
    public sealed record HoverInfo
    {
        internal HoverInfo(int start, int length, string markdown)
        {
            Start = start;
            Length = length;
            Markdown = markdown;
        }

        /// <summary>The start position of the described range.</summary>
        public int Start { get; internal init; }
        /// <summary>The length of the described range.</summary>
        public int Length { get; internal init; }
        /// <summary>The text as Markdown.</summary>
        public string Markdown { get; internal init; }
    }

    /// <summary>The kind of a token for highlighting.</summary>
    public enum SemanticTokenKind
    {
        /// <summary>A table.</summary>
        Table,
        /// <summary>A column.</summary>
        Column,
        /// <summary>A function.</summary>
        Function,
        /// <summary>A parameter with <c>@</c>, an argument name or a value named with <c>let</c>.</summary>
        Parameter,
        /// <summary>A keyword.</summary>
        Keyword,
        /// <summary>An operator.</summary>
        Operator,
        /// <summary>A string.</summary>
        String,
        /// <summary>A number, a timespan or the value of a datetime.</summary>
        Number,
        /// <summary>A comment.</summary>
        Comment,
    }

    /// <summary>A token for highlighting.</summary>
    public sealed record SemanticToken
    {
        internal SemanticToken(int start, int length, SemanticTokenKind kind)
        {
            Start = start;
            Length = length;
            Kind = kind;
        }

        /// <summary>The start position in the source code.</summary>
        public int Start { get; internal init; }
        /// <summary>The length.</summary>
        public int Length { get; internal init; }
        /// <summary>The kind of token.</summary>
        public SemanticTokenKind Kind { get; internal init; }
    }

    /// <summary>The signature help for a function call.</summary>
    public sealed record SignatureHelpInfo
    {
        internal SignatureHelpInfo(string label, string? documentation, IReadOnlyList<SignatureParameter> parameters, int activeParameter)
        {
            Label = label;
            Documentation = documentation;
            Parameters = parameters;
            ActiveParameter = activeParameter;
        }

        /// <summary>The signature of the function.</summary>
        public string Label { get; internal init; }
        /// <summary>The description of the function.</summary>
        public string? Documentation { get; internal init; }
        /// <summary>The parameters of the signature.</summary>
        public IReadOnlyList<SignatureParameter> Parameters { get; internal init; }
        /// <summary>The index of the parameter at the cursor; -1 if none matches.</summary>
        public int ActiveParameter { get; internal init; }
    }

    /// <summary>A parameter in signature help.</summary>
    public sealed record SignatureParameter
    {
        internal SignatureParameter(string label, string? documentation)
        {
            Label = label;
            Documentation = documentation;
        }

        /// <summary>The parameter with name and type, such as <c>text: string</c>.</summary>
        public string Label { get; internal init; }
        /// <summary>The description of the parameter.</summary>
        public string? Documentation { get; internal init; }
    }
}
