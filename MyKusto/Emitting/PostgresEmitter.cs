using System.Globalization;
using System.Text;

namespace MyKusto
{
    public sealed class PostgresEmitter
    {
        private readonly AnalysisContext _context;
        private readonly SqlMapping _mapping;
        private readonly List<string> _stages = [];
        private readonly List<object?> _parameters = [];

        private PostgresEmitter(AnalysisContext context, SqlMapping mapping)
        {
            _context = context;
            _mapping = mapping;
        }

        public static SqlQuery Emit(AnalysisContext context, SqlMapping mapping)
        {
            var emitter = new PostgresEmitter(context, mapping);
            var result = emitter.EmitTabular(context.Document.Expression);
            var sql = new StringBuilder();
            if (emitter._stages.Count > 0)
                sql.Append("WITH\n").Append(string.Join(",\n", emitter._stages)).Append('\n');
            sql.Append("SELECT * FROM ").Append(result);
            return new SqlQuery(sql.ToString(), emitter._parameters);
        }

        private string EmitTabular(ExpressionNode expression)
        {
            return expression switch
            {
                NameReferenceNode table => EmitTable(table),
                ParenthesizedExpressionNode parenthesized => EmitTabular(parenthesized.Expression),
                PipeExpressionNode pipe => EmitPipe(pipe),
                _ => throw new NotSupportedException("A query must start with a table"),
            };
        }

        private string EmitTable(NameReferenceNode reference)
        {
            var name = reference.Identifier.Text;
            var table = _context.Model.FindTable(name) ?? throw new NotSupportedException($"Unknown table '{name}'");
            var mapping = _mapping.FindTable(name) ?? throw new NotSupportedException($"Table '{name}' has no SQL mapping");

            var columns = table.Columns.Select(column =>
            {
                var columnMapping = mapping.FindColumn(column.Name) ?? throw new NotSupportedException($"Column '{name}.{column.Name}' has no SQL mapping");
                return $"{Quote(columnMapping.SqlName)} AS {Quote(column.Name)}";
            });

            return AddStage($"SELECT {string.Join(", ", columns)} FROM {Quote(mapping.SqlName)}");
        }

        private string EmitPipe(PipeExpressionNode pipe)
        {
            var input = EmitTabular(pipe.Source);

            switch (pipe.QueryOperator)
            {
                case WhereOperatorNode where:
                    return AddStage($"SELECT * FROM {input} WHERE {EmitExpression(where.Condition)}");

                case ProjectOperatorNode project:
                {
                    var columns = project.Projections.Projections.Select(projection =>
                        $"{EmitExpression(GetExpression(projection))} AS {Quote(GetName(projection))}");
                    return AddStage($"SELECT {string.Join(", ", columns)} FROM {input}");
                }

                case ExtendOperatorNode extend:
                {
                    var defined = extend.Projections.Projections.ToDictionary(GetName, GetExpression);
                    var output = Scopes.GetOutputColumns(_context, pipe) ?? throw new NotSupportedException("Columns before 'extend' are unknown");
                    var columns = output.Select(column => defined.TryGetValue(column.Name, out var expression)
                        ? $"{EmitExpression(expression)} AS {Quote(column.Name)}"
                        : Quote(column.Name));
                    return AddStage($"SELECT {string.Join(", ", columns)} FROM {input}");
                }

                case FunctionCallOperatorNode call:
                    throw new NotSupportedException($"'{call.Call.Name.Text}' cannot be translated to SQL");

                default:
                    throw new NotSupportedException($"Query operator '{pipe.QueryOperator.GetType().Name}' cannot be translated to SQL");
            }
        }

        private string EmitExpression(ExpressionNode expression)
        {
            return expression switch
            {
                NumberLiteralExpressionNode number => number.Token.Text,
                StringLiteralExpressionNode text => AddParameter(Unescape(text.Token.Text)),
                NameReferenceNode column => Quote(column.Identifier.Text),
                ParenthesizedExpressionNode parenthesized => $"({EmitExpression(parenthesized.Expression)})",
                NotExpressionNode not => $"(NOT {EmitExpression(not.Operand)})",
                FunctionCallExpressionNode call => EmitFunctionCall(call),
                BinaryExpressionNode binary => EmitBinary(binary),
                PipeExpressionNode => throw new NotSupportedException("Subqueries cannot be translated to SQL yet"),
                MissingExpressionNode => throw new NotSupportedException("The query contains errors"),
            };
        }

        private string EmitBinary(BinaryExpressionNode binary)
        {
            var left = EmitExpression(binary.Left);
            var right = EmitExpression(binary.Right);
            return binary switch
            {
                AddExpressionNode => $"({left} + {right})",
                SubtractExpressionNode => $"({left} - {right})",
                MultiplyExpressionNode => $"({left} * {right})",
                DivideExpressionNode => $"({left} / {right})",
                ModuloExpressionNode => $"({left} % {right})",
                EqualsExpressionNode => $"({left} = {right})",
                NotEqualsExpressionNode => $"({left} <> {right})",
                CaseInsensitiveEqualsExpressionNode => $"(lower({left}) = lower({right}))",
                CaseInsensitiveNotEqualsExpressionNode => $"(lower({left}) <> lower({right}))",
                LessThanExpressionNode => $"({left} < {right})",
                LessThanOrEqualExpressionNode => $"({left} <= {right})",
                GreaterThanExpressionNode => $"({left} > {right})",
                GreaterThanOrEqualExpressionNode => $"({left} >= {right})",
                ContainsExpressionNode => $"(strpos(lower({left}), lower({right})) > 0)",
                StartsWithExpressionNode => $"starts_with(lower({left}), lower({right}))",
                EndsWithExpressionNode => $"(right(lower({left}), length({right})) = lower({right}))",
                AndExpressionNode => $"({left} AND {right})",
                OrExpressionNode => $"({left} OR {right})",
            };
        }

        public static bool CanTranslate(FunctionDefinition function) => FunctionTranslations.ContainsKey(function);

        private static readonly Dictionary<FunctionDefinition, Func<IReadOnlyDictionary<string, string>, string>> FunctionTranslations = new(ReferenceEqualityComparer.Instance)
        {
            [BuiltinFunctions.Strlen] = a => $"length({a["text"]})",
            [BuiltinFunctions.Substring] = a => a.TryGetValue("length", out var length)
                ? $"substr({a["text"]}, ({a["start"]}) + 1, {length})"
                : $"substr({a["text"]}, ({a["start"]}) + 1)",
        };

        private string EmitFunctionCall(FunctionCallExpressionNode call)
        {
            var function = _context.Model.FindFunction(call.Name.Text);
            if (function == null || !FunctionTranslations.TryGetValue(function, out var translate))
                throw new NotSupportedException($"Function '{call.Name.Text}' cannot be translated to SQL");

            var arguments = call.Arguments.Arguments.ToDictionary(a => a.Name.Text, a => EmitExpression(a.Value));
            return translate(arguments);
        }

        private string AddStage(string select)
        {
            var name = $"s{_stages.Count}";
            _stages.Add($"{name} AS ({select})");
            return name;
        }

        private string AddParameter(object? value)
        {
            _parameters.Add(value);
            return "$" + _parameters.Count.ToString(CultureInfo.InvariantCulture);
        }

        private static string GetName(ProjectionNode projection) =>
            Scopes.GetProjectionName(projection) ?? throw new NotSupportedException("Computed columns need a name");

        private static ExpressionNode GetExpression(ProjectionNode projection) => projection switch
        {
            NamedProjectionNode named => named.Expression,
            ExpressionProjectionNode unnamed => unnamed.Expression,
        };

        private static string Quote(string identifier) => "\"" + identifier.Replace("\"", "\"\"") + "\"";

        private static string Unescape(string literal)
        {
            var sb = new StringBuilder();
            var end = literal.Length > 1 && literal[^1] == literal[0] ? literal.Length - 1 : literal.Length;
            for (var i = 1; i < end; i++)
            {
                var c = literal[i];
                if (c == '\\' && i + 1 < end)
                {
                    c = literal[++i] switch
                    {
                        'n' => '\n',
                        't' => '\t',
                        'r' => '\r',
                        var other => other,
                    };
                }
                sb.Append(c);
            }
            return sb.ToString();
        }
    }
}
