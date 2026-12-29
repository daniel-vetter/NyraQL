using System.Text;

namespace DVetter.NyraQL
{
    /// <summary>Editor support for scripts: error markers, highlighting, hover, completion and signature help. Needs no database; available as <see cref="QueryEngine.LanguageService"/>.</summary>
    public sealed class LanguageService
    {
        private static readonly Dictionary<string, string> QueryOperatorDocs = new()
        {
            ["where"] = "Filters the rows by a condition.",
            ["project"] = "Selects or computes columns. All other columns are dropped.",
            ["extend"] = "Adds computed columns or overwrites existing ones.",
            ["summarize"] = "Aggregates rows, e.g. `summarize n = count(), sum(value: amount) by purpose`.",
            ["sort"] = "Sorts the rows, e.g. `sort by amount desc, purpose`. Ascending by default.",
            ["take"] = "Returns at most the given number of rows, e.g. `take 10`.",
            ["top"] = "Returns the first rows after sorting, e.g. `top 5 by amount`. Descending by default.",
            ["distinct"] = "Returns the distinct combinations of the columns, e.g. `distinct purpose`.",
            ["count"] = "Returns the number of rows as column `count`.",
            ["join"] = "Joins with a second table, e.g. `join categories on purpose` or `join left categories on purpose == label`.",
            ["project-away"] = "Removes columns, e.g. `project-away bookedAt`.",
            ["project-rename"] = "Renames columns, e.g. `project-rename total = amount`. The order is kept.",
            ["union"] = "Appends the rows of a second table, e.g. `union (archive | where amount > 0)`. Missing columns become null.",
        };
        private static readonly Dictionary<string, string> QueryOperatorInserts = new()
        {
            ["sort"] = "sort by ",
            ["count"] = "count",
        };
        private static readonly Dictionary<string, string> KeywordDocs = new()
        {
            ["by"] = "Introduces the grouping or the sort keys.",
            ["asc"] = "Sort ascending, nulls last.",
            ["desc"] = "Sort descending, nulls first.",
            ["datetime"] = "A point in time, e.g. `datetime(2026-01-31)` or `datetime(2026-01-31 12:00)`.",
            ["on"] = "The columns to join on: `column` or `left == right`.",
            ["inner"] = "Only rows with a match on both sides (default).",
            ["left"] = "All rows of the left side; rows without a match get nulls.",
            ["let"] = "Gives a name to a value or a query, e.g. `let minimum = 100;` or `let big = transactions | where amount > 100;`.",
        };
        private static readonly Dictionary<string, string> OperatorDocs = new()
        {
            ["and"] = "Both conditions must be true.",
            ["or"] = "At least one condition must be true.",
            ["not"] = "Negates a condition.",
            ["contains"] = "The string contains the value, ignoring case.",
            ["startswith"] = "The string starts with the value, ignoring case.",
            ["endswith"] = "The string ends with the value, ignoring case.",
            ["!contains"] = "The string does not contain the value, ignoring case.",
            ["!startswith"] = "The string does not start with the value, ignoring case.",
            ["!endswith"] = "The string does not end with the value, ignoring case.",
            ["=~"] = "Equal, ignoring case.",
            ["!~"] = "Not equal, ignoring case.",
            ["in"] = "The value is one of the listed values, e.g. `purpose in (\"Rent\", \"Power\")`.",
            ["!in"] = "The value is none of the listed values.",
        };
        private static readonly string[] WordOperators = ["and", "or", "contains", "startswith", "endswith", "in", "!contains", "!startswith", "!endswith", "!in"];

        private readonly LanguageModel _model;
        private readonly IReadOnlyList<Func<AnalysisContext, IEnumerable<Diagnostic>>> _analyzers;
        private readonly Func<string, IReadOnlyList<LanguageDiagnostic>>? _warnings;

        internal LanguageService(LanguageModel model, IEnumerable<Func<AnalysisContext, IEnumerable<Diagnostic>>>? analyzers = null, Func<string, IReadOnlyList<LanguageDiagnostic>>? warnings = null)
        {
            _model = model;
            _analyzers = analyzers?.ToList() ?? [];
            _warnings = warnings;
        }

        /// <summary>Returns the warnings of the script with position and message, see <see cref="PreparedQuery.Warnings"/>. Empty while the script contains errors.</summary>
        public IReadOnlyList<LanguageDiagnostic> GetWarnings(string code) => _warnings?.Invoke(code) ?? [];

        /// <summary>Returns the errors in the script with position and message, including those of custom analyzers.</summary>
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

        /// <summary>Returns the tokens for highlighting, sorted by position, including comments.</summary>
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

        /// <summary>Returns the hover text for the position in the script.</summary>
        /// <param name="code">The source code.</param>
        /// <param name="offset">The position in the source code.</param>
        /// <returns>The hover text as Markdown, or <c>null</c> if there is nothing to describe at the position.</returns>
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

        /// <summary>Returns the completion suggestions for the position in the script; none inside comments and strings.</summary>
        /// <param name="code">The source code.</param>
        /// <param name="offset">The cursor position in the source code.</param>
        public IReadOnlyList<CompletionItem> GetCompletions(string code, int offset)
        {
            offset = Math.Clamp(offset, 0, code.Length);
            var context = Analyze(code);
            if (IsInComment(context.Index, offset) || IsInString(context.Index, offset))
                return [];

            var start = offset;
            while (start > 0 && (char.IsLetterOrDigit(code[start - 1]) || code[start - 1] == '_'))
                start--;
            if (start > 0 && code[start - 1] == '@')
                start--;

            var previous = FindPreviousToken(context.Index, start);
            return GetCandidates(context, previous)
                .Select(item => item with { Start = start, Length = offset - start })
                .ToList();
        }

        /// <summary>Formats the signature of a function, such as <c>strlen(text: string) → long</c>.</summary>
        public static string FormatSignature(FunctionDefinition function)
        {
            var parameters = string.Join(", ", function.Parameters.Select(FormatParameter));
            var returnType = function.GetReturnType(new ReturnTypeContext(null, new Dictionary<string, ScalarType>()));
            var result = returnType == null ? (function.HasTableInput ? "table" : "any") : Types.GetDisplayName(returnType);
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
                NumberLiteralExpressionNode or TimeSpanLiteralExpressionNode => SemanticTokenKind.Number,
                DateTimeLiteralExpressionNode literal when literal.Keyword == token => SemanticTokenKind.Keyword,
                DateTimeLiteralExpressionNode literal when literal.Value == token => SemanticTokenKind.Number,
                NegateExpressionNode => SemanticTokenKind.Operator,
                BoolLiteralExpressionNode or NullLiteralExpressionNode => SemanticTokenKind.Keyword,
                ParameterReferenceNode => SemanticTokenKind.Parameter,
                InExpressionNode @in when @in.OperatorToken == token => SemanticTokenKind.Keyword,
                NameReferenceNode name when Scopes.IsTablePosition(context, name) => SemanticTokenKind.Table,
                NameReferenceNode name => Scopes.IsColumn(context, name) || Scopes.FindScalarLet(context, name) == null ? SemanticTokenKind.Column : SemanticTokenKind.Parameter,
                LetStatementNode let when let.Name == token => Scopes.IsTabular(context, let.Expression) ? SemanticTokenKind.Table : SemanticTokenKind.Parameter,
                LetStatementNode let when let.LetKeyword == token => SemanticTokenKind.Keyword,
                LetStatementNode let when let.EqualsToken == token => SemanticTokenKind.Operator,
                FunctionCallExpressionNode call when call.Name == token => SemanticTokenKind.Function,
                ArgumentNode argument when argument.Name == token => SemanticTokenKind.Parameter,
                NamedProjectionNode projection when projection.Name == token => SemanticTokenKind.Column,
                WhereOperatorNode or ProjectOperatorNode or ExtendOperatorNode or NotExpressionNode => SemanticTokenKind.Keyword,
                SortOperatorNode or TakeOperatorNode or SummarizeOperatorNode or SortKeyNode or TopOperatorNode or DistinctOperatorNode or CountOperatorNode or JoinOperatorNode or ProjectAwayOperatorNode or ProjectRenameOperatorNode or UnionOperatorNode => SemanticTokenKind.Keyword,
                JoinConditionNode condition when condition.EqualsToken == token => SemanticTokenKind.Operator,
                JoinConditionNode => SemanticTokenKind.Column,
                BinaryExpressionNode binary when binary.OperatorToken == token => char.IsLetter(token.Text.TrimStart('!').FirstOrDefault()) ? SemanticTokenKind.Keyword : SemanticTokenKind.Operator,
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
                case NameReferenceNode name when Scopes.IsTablePosition(context, name) && Scopes.FindLet(context, name) is { } let:
                    return DescribeLet(context, let);
                case NameReferenceNode name when !Scopes.IsColumn(context, name) && Scopes.FindScalarLet(context, name) is { } let:
                    return DescribeLet(context, let);
                case LetStatementNode let when let.Name == token:
                    return DescribeLet(context, let);
                case NameReferenceNode name when Scopes.IsTablePosition(context, name):
                {
                    var table = _model.FindTable(token.Text);
                    if (table == null)
                        return null;
                    var columns = string.Join("\n", table.Columns.Select(c => $"- `{c.Name}`: {FormatType(c.Type)}"));
                    return $"**{table.Name}** (table)\n\n{columns}";
                }
                case NameReferenceNode name:
                {
                    var column = Scopes.GetColumnsInScope(context, name)?.FirstOrDefault(c => c.Name == token.Text);
                    return column == null ? null : $"**{column.Name}**: {FormatType(column.Type)} (column)";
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
                    return $"**{parameter.Name}**: {FormatParameterType(parameter)} (parameter{optional})" + (parameter.Description == null ? "" : $"\n\n{parameter.Description}");
                }
                case ParameterReferenceNode parameter when _model.FindParameter(parameter.Name) is { } definition:
                    return $"**@{definition.Name}**: {FormatType(definition.Type)} (application parameter)" + (definition.Description == null ? "" : $"\n\n{definition.Description}");
                case NamedProjectionNode projection when projection.Name == token:
                    return $"**{token.Text}**: {FormatType(Types.GetType(context, projection.Expression))} (computed column)";
                case WhereOperatorNode or ProjectOperatorNode or ExtendOperatorNode or SortOperatorNode or TakeOperatorNode or SummarizeOperatorNode or SortKeyNode or DateTimeLiteralExpressionNode or TopOperatorNode or DistinctOperatorNode or CountOperatorNode or JoinOperatorNode or ProjectAwayOperatorNode or ProjectRenameOperatorNode or UnionOperatorNode or LetStatementNode
                    when QueryOperatorDocs.TryGetValue(token.Text, out var queryDoc) || KeywordDocs.TryGetValue(token.Text, out queryDoc):
                    return $"**{token.Text}**\n\n{queryDoc}";
                case TimeSpanLiteralExpressionNode when Literals.TryParseTimeSpan(token.Text, out var span):
                    return $"**{token.Text}**: timespan ({span.ToString("c", System.Globalization.CultureInfo.InvariantCulture)})";
                case NotExpressionNode or BinaryExpressionNode or InExpressionNode:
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
                return [Keyword("let"), .. Tables(context, previous, includeResults: true)];

            var parent = context.Index.GetParent(previous);
            var inAggregation = IsInAggregation(context, previous, parent);
            return (previous.Text, parent) switch
            {
                ("|", PipeExpressionNode) => QueryOperators(),
                ("(", FunctionCallExpressionNode call) => Parameters(context, call),
                (":", ArgumentNode argument) when Scopes.IsTableArgument(context, argument) => Tables(context, previous),
                (":", ArgumentNode argument) when Scopes.GetParameter(context, argument) is { Type: OpaqueType resultType } => Results(context, previous, resultType),
                (",", ArgumentListNode list) when context.Index.GetParent(list) is FunctionCallExpressionNode call => Parameters(context, call),
                ("(", ParenthesizedExpressionNode parenthesized) when Scopes.IsTablePosition(context, parenthesized) => Tables(context, previous),
                ("sort", SortOperatorNode) => [Keyword("by")],
                ("join", JoinOperatorNode) => [Keyword("left"), Keyword("inner"), .. Tables(context, previous)],
                ("inner" or "left", JoinOperatorNode) => Tables(context, previous),
                ("union", UnionOperatorNode) => Tables(context, previous),
                ("let", LetStatementNode) => [],
                ("=", LetStatementNode) => [.. ExpressionItems(context, previous, inAggregation), .. Tables(context, previous)],
                (";", LetStatementNode) => [Keyword("let"), .. Tables(context, previous, includeResults: true)],
                ("(", InExpressionNode) => [.. ExpressionItems(context, previous, inAggregation), .. Tables(context, previous)],
                ("on" or ",", JoinOperatorNode or JoinConditionListNode) => JoinColumns(context, previous, left: true),
                ("==", JoinConditionNode) => JoinColumns(context, previous, left: false),
                (_, JoinConditionNode) => [],
                ("top", TopOperatorNode) or ("count", CountOperatorNode) => [],
                ("take", TakeOperatorNode) or ("asc" or "desc", SortKeyNode) => [],
                _ when IsCompleteOperand(previous, parent) => parent is NameReferenceNode name && Scopes.IsTablePosition(context, name)
                    ? []
                    : AfterOperand(context, previous, inAggregation),
                _ => ExpressionItems(context, previous, inAggregation),
            };
        }

        private IEnumerable<CompletionItem> AfterOperand(AnalysisContext context, TokenNode previous, bool inAggregation)
        {
            var ancestors = context.Index.GetAncestors(previous).ToList();
            if (ancestors.OfType<SortKeyNode>().Any())
            {
                yield return Keyword("asc");
                yield return Keyword("desc");
            }
            foreach (var item in Operators())
                yield return item;
            if (inAggregation && ancestors.OfType<SummarizeOperatorNode>().FirstOrDefault() is { ByKeyword: null })
                yield return Keyword("by");
        }

        private bool IsInAggregation(AnalysisContext context, TokenNode previous, SyntaxNode? parent)
        {
            if (parent is SummarizeOperatorNode summarize && summarize.SummarizeKeyword == previous)
                return true;

            var ancestors = context.Index.GetAncestors(previous).ToList();
            var insideAggregate = (parent is FunctionCallExpressionNode { } openCall && openCall.OpenParen == previous ? [openCall] : ancestors.OfType<ArgumentListNode>().Select(context.Index.GetParent))
                .OfType<FunctionCallExpressionNode>()
                .Any(call => _model.FindFunction(call.Name.Text) is { IsAggregate: true });
            var list = ancestors.OfType<ProjectionListNode>().FirstOrDefault();
            return !insideAggregate && list != null && Scopes.IsAggregationList(context, list);
        }

        private static CompletionItem Keyword(string keyword) =>
            Item(keyword, CompletionKind.Keyword, "keyword", KeywordDocs.GetValueOrDefault(keyword), keyword + " ");

        private static IEnumerable<CompletionItem> JoinColumns(AnalysisContext context, TokenNode previous, bool left)
        {
            var join = context.Index.GetAncestors(previous).OfType<JoinOperatorNode>().FirstOrDefault()
                ?? context.Index.GetParent(previous) as JoinOperatorNode;
            if (join == null || context.Index.GetParent(join) is not PipeExpressionNode pipe)
                return [];
            var columns = left ? Scopes.GetOutputColumns(context, pipe.Source) : Scopes.GetOutputColumns(context, join.Right);
            return (columns ?? []).Select(c => Item(c.Name, CompletionKind.Column, FormatType(c.Type), left ? "column of the left side" : "column of the joined table"));
        }

        private static bool IsCompleteOperand(TokenNode token, SyntaxNode? parent) => parent switch
        {
            NameReferenceNode or LiteralExpressionNode => true,
            ParenthesizedExpressionNode parenthesized => parenthesized.CloseParen == token,
            FunctionCallExpressionNode call => call.CloseParen == token,
            InExpressionNode @in => @in.CloseParen == token,
            DateTimeLiteralExpressionNode literal => literal.CloseParen == token,
            _ => false,
        };

        private IEnumerable<CompletionItem> Tables(AnalysisContext context, SyntaxNode? position, bool includeResults = false)
        {
            var lets = position == null ? [] : Scopes.GetVisibleLets(context, position).Where(l => Scopes.IsTabular(context, l.Expression)).ToList();
            foreach (var let in lets.DistinctBy(l => l.Name.Text))
                yield return Item(let.Name.Text, CompletionKind.Table, "let, table", DescribeLet(context, let));
            foreach (var table in _model.Tables)
                yield return Item(table.Name, CompletionKind.Table, $"table, {table.Columns.Count} columns", DescribeColumns(table.Columns));
            foreach (var function in _model.Functions.Where(f => !f.HasTableInput && !f.IsAggregate).OrderBy(f => f.Name))
            {
                if (StaticReturnType(function) is TableType || includeResults && StaticReturnType(function) is OpaqueType)
                    yield return FunctionItem(function);
            }
        }

        private IEnumerable<CompletionItem> Results(AnalysisContext context, TokenNode previous, OpaqueType type)
        {
            foreach (var let in Scopes.GetVisibleLets(context, previous).Where(l => Types.GetDataType(context, l.Expression) is OpaqueType o && o.Name == type.Name).DistinctBy(l => l.Name.Text))
                yield return Item(let.Name.Text, CompletionKind.Parameter, $"{type.Name} (let)", null);
            foreach (var function in _model.Functions.Where(f => !f.HasTableInput && StaticReturnType(f) is OpaqueType o && o.Name == type.Name).OrderBy(f => f.Name))
                yield return FunctionItem(function);
        }

        private static DataType? StaticReturnType(FunctionDefinition function) =>
            function.GetReturnType(new ReturnTypeContext(null, new Dictionary<string, ScalarType>()));

        private static string DescribeColumns(IEnumerable<ColumnDefinition> columns) =>
            string.Join("\n", columns.Select(c => $"- `{c.Name}`: {FormatType(c.Type)}"));

        private static string DescribeLet(AnalysisContext context, LetStatementNode let) =>
            Scopes.IsTabular(context, let.Expression)
                ? $"**{let.Name.Text}** (let, table)\n\n{DescribeColumns(Scopes.GetOutputColumns(context, let.Expression) ?? [])}"
                : $"**{let.Name.Text}**: {FormatDataType(Types.GetDataType(context, let.Expression))} (let)";

        private static string FormatDataType(DataType type) => type is ScalarType scalar ? FormatType(scalar) : Types.GetDisplayName(type);

        private IEnumerable<CompletionItem> QueryOperators()
        {
            foreach (var (keyword, doc) in QueryOperatorDocs)
                yield return Item(keyword, CompletionKind.Keyword, "Operator", doc, QueryOperatorInserts.GetValueOrDefault(keyword, keyword + " "));
            foreach (var function in _model.Functions.Where(f => f.HasTableInput).OrderBy(f => f.Name))
                yield return FunctionItem(function);
        }

        private IEnumerable<CompletionItem> Operators() =>
            WordOperators.Select(o => Item(o, CompletionKind.Operator, "Operator", OperatorDocs[o], o is "in" or "!in" ? o + " (" : o + " "));

        private IEnumerable<CompletionItem> ExpressionItems(AnalysisContext context, TokenNode previous, bool inAggregation)
        {
            if (inAggregation)
            {
                foreach (var function in _model.Functions.Where(f => f.IsAggregate).OrderBy(f => f.Name))
                    yield return FunctionItem(function);
            }
            if (previous.Text == "summarize" && previous == (context.Index.GetParent(previous) as SummarizeOperatorNode)?.SummarizeKeyword)
            {
                yield return Keyword("by");
                yield break;
            }
            foreach (var parameter in _model.Parameters.OrderBy(p => p.Name))
                yield return Item("@" + parameter.Name, CompletionKind.Parameter, FormatType(parameter.Type), parameter.Description);
            foreach (var column in Scopes.GetColumnsInScope(context, previous) ?? [])
                yield return Item(column.Name, CompletionKind.Column, FormatType(column.Type), null);
            foreach (var let in Scopes.GetVisibleLets(context, previous).Where(l => !Scopes.IsTabular(context, l.Expression) && Types.GetDataType(context, l.Expression) is ScalarType).DistinctBy(l => l.Name.Text))
                yield return Item(let.Name.Text, CompletionKind.Parameter, FormatType(Types.GetType(context, let.Expression)) + " (let)", null);
            foreach (var function in _model.Functions.Where(f => !f.HasTableInput && !f.IsAggregate && StaticReturnType(f) is not (TableType or OpaqueType)).OrderBy(f => f.Name))
                yield return FunctionItem(function);
            yield return Item("not", CompletionKind.Keyword, "Operator", OperatorDocs["not"], "not ");
        }

        private IEnumerable<CompletionItem> Parameters(AnalysisContext context, FunctionCallExpressionNode call)
        {
            var function = _model.FindFunction(call.Name.Text);
            if (function == null)
                yield break;

            var given = call.Arguments.Arguments.Where(FunctionArguments.IsNamed).Select(a => a.Name.Text).ToHashSet();
            foreach (var parameter in function.Parameters.Where(p => !given.Contains(p.Name)))
                yield return Item(parameter.Name, CompletionKind.Parameter, FormatParameterType(parameter) + (parameter.IsRequired ? "" : " (optional)"), parameter.Description, parameter.Name + ": ");
        }

        private static CompletionItem FunctionItem(FunctionDefinition function)
        {
            var required = function.Parameters.Count == 1
                ? ["${1}"]
                : function.Parameters.Where(p => p.IsRequired).Select((p, i) => $"{p.Name}: ${{{i + 1}}}");
            return new CompletionItem(function.Name, CompletionKind.Function, FormatSignature(function), function.Description,
                $"{function.Name}({string.Join(", ", required)})$0", true, 0, 0);
        }

        /// <summary>Returns the signature help for the function call whose parentheses contain the position.</summary>
        /// <param name="code">The source code.</param>
        /// <param name="offset">The cursor position in the source code.</param>
        /// <returns>The signature with the active parameter, or <c>null</c> outside a call to a known function.</returns>
        public SignatureHelpInfo? GetSignatureHelp(string code, int offset)
        {
            var context = Analyze(code);
            var index = context.Index;
            var call = index.GetAll<FunctionCallExpressionNode>()
                .Where(c =>
                {
                    var open = index.GetSpan(c.OpenParen);
                    var close = index.GetSpan(c.CloseParen);
                    return open.Length > 0 && open.End <= offset && (close.Length == 0 || offset <= close.Start);
                })
                .MaxBy(c => index.GetSpan(c.OpenParen).Start);
            if (call == null || _model.FindFunction(call.Name.Text) is not { } function)
                return null;

            var argumentIndex = call.Arguments.Commas.Count(comma => index.GetSpan(comma).End <= offset);
            var argument = argumentIndex < call.Arguments.Arguments.Count ? call.Arguments.Arguments[argumentIndex] : null;
            var given = call.Arguments.Arguments.Where(a => a != argument && FunctionArguments.IsNamed(a)).Select(a => a.Name.Text).ToHashSet();
            var active = argument != null && FunctionArguments.IsNamed(argument)
                ? function.Parameters.ToList().FindIndex(p => p.Name == argument.Name.Text)
                : function.Parameters.Count == 1 ? 0 : function.Parameters.ToList().FindIndex(p => !given.Contains(p.Name));

            return new SignatureHelpInfo(
                FormatSignature(function),
                function.Description,
                function.Parameters.Select(p => new SignatureParameter(FormatParameter(p), p.Description)).ToList(),
                active);
        }

        private static string FormatParameter(ParameterDefinition parameter) =>
            $"{parameter.Name}{(parameter.IsRequired ? "" : "?")}: {FormatParameterType(parameter)}";

        private static string FormatParameterType(ParameterDefinition parameter) => parameter.Type switch
        {
            TableType { Columns: { } columns } => $"table({string.Join(", ", columns.Select(c => $"{c.Name}: {c.Type.Name}"))})",
            var type => Types.GetDisplayName(type),
        };

        private static CompletionItem Item(string label, CompletionKind kind, string? detail, string? documentation, string? insertText = null) =>
            new(label, kind, detail, documentation, insertText ?? label, false, 0, 0);

        private static string FormatType(ScalarType type) => type.Name;
    }
}
