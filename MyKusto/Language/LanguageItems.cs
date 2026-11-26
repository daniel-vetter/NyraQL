namespace MyKusto
{
    /// <summary>Ein Fehler im Skript, für die Markierung im Editor.</summary>
    public sealed record LanguageDiagnostic
    {
        internal LanguageDiagnostic(int start, int length, string message)
        {
            Start = start;
            Length = length;
            Message = message;
        }

        /// <summary>Die Startposition im Quelltext.</summary>
        public int Start { get; internal init; }
        /// <summary>Die Länge des markierten Bereichs.</summary>
        public int Length { get; internal init; }
        /// <summary>Die Meldung.</summary>
        public string Message { get; internal init; }
    }

    /// <summary>Die Art eines Vorschlags der Vervollständigung.</summary>
    public enum CompletionKind
    {
        /// <summary>Eine Tabelle.</summary>
        Table,
        /// <summary>Eine Spalte.</summary>
        Column,
        /// <summary>Eine Funktion.</summary>
        Function,
        /// <summary>Ein Parameter mit <c>@</c>, ein Parametername einer Funktion oder ein mit <c>let</c> benannter Wert.</summary>
        Parameter,
        /// <summary>Ein Schlüsselwort.</summary>
        Keyword,
        /// <summary>Ein Operator.</summary>
        Operator,
    }

    /// <summary>Ein Vorschlag der Vervollständigung.</summary>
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

        /// <summary>Der angezeigte Text.</summary>
        public string Label { get; internal init; }
        /// <summary>Die Art des Vorschlags.</summary>
        public CompletionKind Kind { get; internal init; }
        /// <summary>Kurze Zusatzinformation, etwa eine Signatur oder ein Typ.</summary>
        public string? Detail { get; internal init; }
        /// <summary>Die Beschreibung.</summary>
        public string? Documentation { get; internal init; }
        /// <summary>Der einzufügende Text.</summary>
        public string InsertText { get; internal init; }
        /// <summary>Ob <see cref="InsertText"/> ein Snippet mit Platzhaltern wie <c>${1}</c> ist.</summary>
        public bool IsSnippet { get; internal init; }
        /// <summary>Die Startposition des zu ersetzenden Bereichs.</summary>
        public int Start { get; internal init; }
        /// <summary>Die Länge des zu ersetzenden Bereichs.</summary>
        public int Length { get; internal init; }
    }

    /// <summary>Der Hover-Text für eine Stelle im Skript.</summary>
    public sealed record HoverInfo
    {
        internal HoverInfo(int start, int length, string markdown)
        {
            Start = start;
            Length = length;
            Markdown = markdown;
        }

        /// <summary>Die Startposition des beschriebenen Bereichs.</summary>
        public int Start { get; internal init; }
        /// <summary>Die Länge des beschriebenen Bereichs.</summary>
        public int Length { get; internal init; }
        /// <summary>Der Text als Markdown.</summary>
        public string Markdown { get; internal init; }
    }

    /// <summary>Die Art eines Tokens für die Hervorhebung.</summary>
    public enum SemanticTokenKind
    {
        /// <summary>Eine Tabelle.</summary>
        Table,
        /// <summary>Eine Spalte.</summary>
        Column,
        /// <summary>Eine Funktion.</summary>
        Function,
        /// <summary>Ein Parameter mit <c>@</c>, ein Argumentname oder ein mit <c>let</c> benannter Wert.</summary>
        Parameter,
        /// <summary>Ein Schlüsselwort.</summary>
        Keyword,
        /// <summary>Ein Operator.</summary>
        Operator,
        /// <summary>Ein Text.</summary>
        String,
        /// <summary>Eine Zahl, eine Zeitspanne oder der Wert eines Zeitpunkts.</summary>
        Number,
        /// <summary>Ein Kommentar.</summary>
        Comment,
    }

    /// <summary>Ein Token für die Hervorhebung.</summary>
    public sealed record SemanticToken
    {
        internal SemanticToken(int start, int length, SemanticTokenKind kind)
        {
            Start = start;
            Length = length;
            Kind = kind;
        }

        /// <summary>Die Startposition im Quelltext.</summary>
        public int Start { get; internal init; }
        /// <summary>Die Länge.</summary>
        public int Length { get; internal init; }
        /// <summary>Die Art des Tokens.</summary>
        public SemanticTokenKind Kind { get; internal init; }
    }

    /// <summary>Die Signaturhilfe für einen Funktionsaufruf.</summary>
    public sealed record SignatureHelpInfo
    {
        internal SignatureHelpInfo(string label, string? documentation, IReadOnlyList<SignatureParameter> parameters, int activeParameter)
        {
            Label = label;
            Documentation = documentation;
            Parameters = parameters;
            ActiveParameter = activeParameter;
        }

        /// <summary>Die Signatur der Funktion.</summary>
        public string Label { get; internal init; }
        /// <summary>Die Beschreibung der Funktion.</summary>
        public string? Documentation { get; internal init; }
        /// <summary>Die Parameter der Signatur.</summary>
        public IReadOnlyList<SignatureParameter> Parameters { get; internal init; }
        /// <summary>Die Position des Parameters, an dem der Cursor steht; -1, wenn keiner passt.</summary>
        public int ActiveParameter { get; internal init; }
    }

    /// <summary>Ein Parameter in der Signaturhilfe.</summary>
    public sealed record SignatureParameter
    {
        internal SignatureParameter(string label, string? documentation)
        {
            Label = label;
            Documentation = documentation;
        }

        /// <summary>Der Parameter mit Name und Typ, etwa <c>text: string</c>.</summary>
        public string Label { get; internal init; }
        /// <summary>Die Beschreibung des Parameters.</summary>
        public string? Documentation { get; internal init; }
    }
}
