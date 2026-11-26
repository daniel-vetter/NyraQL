using System.Text;

namespace MyKusto
{
    public sealed class LanguageService
    {
        private static readonly Dictionary<string, string> QueryOperatorDocs = new()
        {
            ["where"] = "Filtert die Zeilen nach einer Bedingung.",
            ["project"] = "Wählt oder berechnet Spalten. Alle anderen Spalten entfallen.",
            ["extend"] = "Fügt berechnete Spalten hinzu oder überschreibt bestehende.",
        };
        private static readonly Dictionary<string, string> OperatorDocs = new()
        {
            ["and"] = "Beide Bedingungen müssen zutreffen.",
            ["or"] = "Mindestens eine Bedingung muss zutreffen.",
            ["not"] = "Kehrt eine Bedingung um.",
            ["contains"] = "Der Text enthält den Wert, ohne Beachtung der Groß-/Kleinschreibung.",
            ["startswith"] = "Der Text beginnt mit dem Wert, ohne Beachtung der Groß-/Kleinschreibung.",
            ["endswith"] = "Der Text endet mit dem Wert, ohne Beachtung der Groß-/Kleinschreibung.",
            ["=~"] = "Gleich, ohne Beachtung der Groß-/Kleinschreibung.",
            ["!~"] = "Ungleich, ohne Beachtung der Groß-/Kleinschreibung.",
        };
        private static readonly string[] WordOperators = ["and", "or", "contains", "startswith", "endswith"];

        private readonly LanguageModel _model;
        private readonly IReadOnlyList<Func<AnalysisContext, IEnumerable<Diagnostic>>> _analyzers;

        public LanguageService(LanguageModel model, IEnumerable<Func<AnalysisContext, IEnumerable<Diagnostic>>>? analyzers = null)
        {
            _model = model;
            _analyzers = analyzers?.ToList() ?? [];
        }

        public IReadOnlyList<LanguageDiagnostic> GetDiagnostics(string code)
        {
            var context = Analyze(code);
            return SemanticAnalyzer.Analyze(context, _analyzers)
                .Select(d =>
                {
                    var span = context.Index.GetSpan(d.Node);
                    var (start, length) = Widen(context.Index.Text, span.Start, span.Length);
                    return new LanguageDiagnostic(start, length, d.Message);
                })
                .ToList();
        }

        public IReadOnlyList<SemanticToken> GetSemanticTokens(string code)
        {
            var context = Analyze(code);
            var index = context.Index;
            var result = new List<SemanticToken>();
            foreach (var token in index.Tokens)
            {
                var span = index.GetSpan(token);
                AddComments(result, token.LeadingTrivia, span.Start - token.LeadingTrivia.Length);
                if (span.Length > 0 && Classify(context, token) is { } kind)
                    result.Add(new SemanticToken(span.Start, span.Length, kind));
            }
            return result.OrderBy(t => t.Start).ToList();
        }

        public HoverInfo? GetHover(string code, int offset)
        {
            var context = Analyze(code);
            var index = context.Index;
            var token = index.FindTokenAt(offset);
            if (token == null)
                return null;

            var markdown = Describe(context, token);
            if (markdown == null)
                return null;
            var span = index.GetSpan(token);
            return new HoverInfo(span.Start, span.Length, markdown);
        }

        public IReadOnlyList<CompletionItem> GetCompletions(string code, int offset)
        {
            offset = Math.Clamp(offset, 0, code.Length);
            var context = Analyze(code);
            if (IsInComment(context.Index, offset) || IsInString(context.Index, offset))
                return [];

            var start = offset;
            while (start > 0 && (char.IsLetterOrDigit(code[start - 1]) || code[start - 1] == '_'))
                start--;

            var previous = FindPreviousToken(context.Index, start);
            return GetCandidates(context, previous)
                .Select(item => item with { Start = start, Length = offset - start })
                .ToList();
        }

        public static string FormatSignature(FunctionDefinition function)
        {
            var parameters = string.Join(", ", function.Parameters.Select(p => $"{p.Name}{(p.IsRequired ? "" : "?")}: {FormatType(p.Type)}"));
            var returnType = function.GetReturnType(new ReturnTypeContext(null, new Dictionary<string, ScalarType>()));
            var result = returnType == null ? (function.HasTableInput ? "table" : "unknown") : Types.GetDisplayName(returnType);
            return $"{(function.HasTableInput ? "| " : "")}{function.Name}({parameters}) → {result}";
        }

        private AnalysisContext Analyze(string code)
        {
            var document = Parser.Parse(code);
            return new AnalysisContext(document, SyntaxIndex.Build(document), _model);
        }

        private static (int Start, int Length) Widen(string text, int start, int length)
        {
            if (length > 0)
                return (start, length);
            if (start < text.Length && text[start] is not ('\n' or '\r'))
                return (start, 1);
            if (start > 0)
                return (start - 1, 1);
            return (start, 0);
        }

        private static SemanticTokenKind? Classify(AnalysisContext context, TokenNode token)
        {
            var parent = context.Index.GetParent(token);
            return parent switch
            {
                StringLiteralExpressionNode => SemanticTokenKind.String,
                NumberLiteralExpressionNode => SemanticTokenKind.Number,
                NameReferenceNode name => Scopes.IsTablePosition(context, name) ? SemanticTokenKind.Table : SemanticTokenKind.Column,
                FunctionCallExpressionNode call when call.Name == token => SemanticTokenKind.Function,
                ArgumentNode argument when argument.Name == token => SemanticTokenKind.Parameter,
                NamedProjectionNode projection when projection.Name == token => SemanticTokenKind.Column,
                WhereOperatorNode or ProjectOperatorNode or ExtendOperatorNode or NotExpressionNode => SemanticTokenKind.Keyword,
                BinaryExpressionNode binary when binary.OperatorToken == token => char.IsLetter(token.Text[0]) ? SemanticTokenKind.Keyword : SemanticTokenKind.Operator,
                PipeExpressionNode pipe when pipe.Pipe == token => SemanticTokenKind.Operator,
                _ => null,
            };
        }

        private static void AddComments(List<SemanticToken> result, string trivia, int triviaStart)
        {
            var i = 0;
            while ((i = trivia.IndexOf("//", i, StringComparison.Ordinal)) >= 0)
            {
                var end = trivia.IndexOf('\n', i);
                if (end < 0)
                    end = trivia.Length;
                if (end > i && trivia[end - 1] == '\r')
                    end--;
                result.Add(new SemanticToken(triviaStart + i, end - i, SemanticTokenKind.Comment));
                i = end;
            }
        }

        private string? Describe(AnalysisContext context, TokenNode token)
        {
            var parent = context.Index.GetParent(token);
            switch (parent)
            {
                case NameReferenceNode name when Scopes.IsTablePosition(context, name):
                {
                    var table = _model.FindTable(token.Text);
                    if (table == null)
                        return null;
                    var columns = string.Join("\n", table.Columns.Select(c => $"- `{c.Name}`: {FormatType(c.Type)}"));
                    return $"**{table.Name}** (Tabelle)\n\n{columns}";
                }
                case NameReferenceNode name:
                {
                    var column = Scopes.GetColumnsInScope(context, name)?.FirstOrDefault(c => c.Name == token.Text);
                    return column == null ? null : $"**{column.Name}**: {FormatType(column.Type)} (Spalte)";
                }
                case FunctionCallExpressionNode call when call.Name == token:
                {
                    var function = _model.FindFunction(token.Text);
                    return function == null ? null : DescribeFunction(function);
                }
                case ArgumentNode argument when argument.Name == token:
                {
                    var call = context.Index.GetAncestors(argument).OfType<FunctionCallExpressionNode>().FirstOrDefault();
                    var parameter = call == null ? null : _model.FindFunction(call.Name.Text)?.Parameters.FirstOrDefault(p => p.Name == token.Text);
                    if (parameter == null)
                        return null;
                    var optional = parameter.IsRequired ? "" : ", optional";
                    return $"**{parameter.Name}**: {FormatType(parameter.Type)} (Parameter{optional})" + (parameter.Description == null ? "" : $"\n\n{parameter.Description}");
                }
                case NamedProjectionNode projection when projection.Name == token:
                    return $"**{token.Text}**: {FormatType(Types.GetType(context, projection.Expression))} (berechnete Spalte)";
                case WhereOperatorNode or ProjectOperatorNode or ExtendOperatorNode:
                    return QueryOperatorDocs.TryGetValue(token.Text, out var queryDoc) ? $"**{token.Text}**\n\n{queryDoc}" : null;
                case NotExpressionNode or BinaryExpressionNode:
                    return OperatorDocs.TryGetValue(token.Text, out var operatorDoc) ? $"**{token.Text}**\n\n{operatorDoc}" : null;
                default:
                    return null;
            }
        }

        private static string DescribeFunction(FunctionDefinition function)
        {
            var text = new StringBuilder($"```\n{FormatSignature(function)}\n```");
            if (function.Description != null)
                text.Append("\n\n").Append(function.Description);
            foreach (var parameter in function.Parameters.Where(p => p.Description != null))
                text.Append($"\n\n`{parameter.Name}`: {parameter.Description}");
            return text.ToString();
        }

        private static bool IsInComment(SyntaxIndex index, int offset)
        {
            foreach (var token in index.Tokens)
            {
                var span = index.GetSpan(token);
                var triviaStart = span.Start - token.LeadingTrivia.Length;
                if (offset < triviaStart || offset > span.Start)
                    continue;

                var local = offset - triviaStart;
                var lineStart = token.LeadingTrivia.LastIndexOf('\n', Math.Max(0, local - 1)) + 1;
                if (local > 0 && token.LeadingTrivia.IndexOf("//", lineStart, StringComparison.Ordinal) is var comment and >= 0 && comment < local)
                    return true;
            }
            return false;
        }

        private static bool IsInString(SyntaxIndex index, int offset)
        {
            var token = index.FindTokenAt(offset);
            if (token == null || index.GetParent(token) is not StringLiteralExpressionNode literal)
                return false;
            var span = index.GetSpan(token);
            return offset > span.Start && (offset < span.End || token.Error != null || literal.Error != null || span.Length < 2);
        }

        private static TokenNode? FindPreviousToken(SyntaxIndex index, int start)
        {
            TokenNode? previous = null;
            foreach (var token in index.Tokens)
            {
                var span = index.GetSpan(token);
                if (span.Length == 0)
                    continue;
                if (span.End > start)
                    break;
                previous = token;
            }
            return previous;
        }

        private IEnumerable<CompletionItem> GetCandidates(AnalysisContext context, TokenNode? previous)
        {
            if (previous == null)
                return Tables();

            var parent = context.Index.GetParent(previous);
            return (previous.Text, parent) switch
            {
                ("|", PipeExpressionNode) => QueryOperators(),
                ("(", FunctionCallExpressionNode call) => Parameters(context, call),
                (",", ArgumentListNode list) when context.Index.GetParent(list) is FunctionCallExpressionNode call => Parameters(context, call),
                ("(", ParenthesizedExpressionNode parenthesized) when Scopes.IsTablePosition(context, parenthesized) => Tables(),
                _ when IsCompleteOperand(previous, parent) => parent is NameReferenceNode name && Scopes.IsTablePosition(context, name) ? [] : Operators(),
                _ => ExpressionItems(context, previous),
            };
        }

        private static bool IsCompleteOperand(TokenNode token, SyntaxNode? parent) => parent switch
        {
            NameReferenceNode or LiteralExpressionNode => true,
            ParenthesizedExpressionNode parenthesized => parenthesized.CloseParen == token,
            FunctionCallExpressionNode call => call.CloseParen == token,
            _ => false,
        };

        private IEnumerable<CompletionItem> Tables() =>
            _model.Tables.Select(t => Item(t.Name, CompletionKind.Table, $"Tabelle, {t.Columns.Count} Spalten",
                string.Join("\n", t.Columns.Select(c => $"- `{c.Name}`: {FormatType(c.Type)}"))));

        private IEnumerable<CompletionItem> QueryOperators()
        {
            foreach (var (keyword, doc) in QueryOperatorDocs)
                yield return Item(keyword, CompletionKind.Keyword, "Operator", doc, keyword + " ");
            foreach (var function in _model.Functions.Where(f => f.HasTableInput).OrderBy(f => f.Name))
                yield return FunctionItem(function);
        }

        private IEnumerable<CompletionItem> Operators() =>
            WordOperators.Select(o => Item(o, CompletionKind.Operator, "Operator", OperatorDocs[o], o + " "));

        private IEnumerable<CompletionItem> ExpressionItems(AnalysisContext context, TokenNode previous)
        {
            foreach (var column in Scopes.GetColumnsInScope(context, previous) ?? [])
                yield return Item(column.Name, CompletionKind.Column, FormatType(column.Type), null);
            foreach (var function in _model.Functions.Where(f => !f.HasTableInput).OrderBy(f => f.Name))
                yield return FunctionItem(function);
            yield return Item("not", CompletionKind.Keyword, "Operator", OperatorDocs["not"], "not ");
        }

        private IEnumerable<CompletionItem> Parameters(AnalysisContext context, FunctionCallExpressionNode call)
        {
            var function = _model.FindFunction(call.Name.Text);
            if (function == null)
                yield break;

            var given = call.Arguments.Arguments.Where(a => a.Colon.Text == ":").Select(a => a.Name.Text).ToHashSet();
            foreach (var parameter in function.Parameters.Where(p => !given.Contains(p.Name)))
                yield return Item(parameter.Name, CompletionKind.Parameter, FormatType(parameter.Type) + (parameter.IsRequired ? "" : " (optional)"), parameter.Description, parameter.Name + ": ");
        }

        private static CompletionItem FunctionItem(FunctionDefinition function)
        {
            var required = function.Parameters.Where(p => p.IsRequired).Select((p, i) => $"{p.Name}: ${{{i + 1}}}");
            return new CompletionItem(function.Name, CompletionKind.Function, FormatSignature(function), function.Description,
                $"{function.Name}({string.Join(", ", required)})$0", true, 0, 0);
        }

        private static CompletionItem Item(string label, CompletionKind kind, string? detail, string? documentation, string? insertText = null) =>
            new(label, kind, detail, documentation, insertText ?? label, false, 0, 0);

        private static string FormatType(ScalarType type) => type.ToString().ToLowerInvariant();
    }
}
