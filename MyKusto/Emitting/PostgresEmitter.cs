using System.Globalization;
using System.Text;

namespace MyKusto
{
    public sealed class PostgresEmitter
    {
        private readonly LanguageModel _model;
        private readonly SqlMapping _mapping;
        private readonly List<string> _stages = [];
        private readonly List<object?> _parameters = [];

        private PostgresEmitter(LanguageModel model, SqlMapping mapping)
        {
            _model = model;
            _mapping = mapping;
        }

        public static SqlQuery Emit(AnalysisContext context, SqlMapping mapping) => Emit(QueryPlanner.Build(context), mapping);

        public static SqlQuery Emit(QueryPlan plan, SqlMapping mapping)
        {
            var emitter = new PostgresEmitter(plan.Model, mapping);
            var result = "";
            foreach (var stage in plan.Stages)
                result = emitter.EmitStage(stage, result);

            var sql = new StringBuilder();
            if (emitter._stages.Count > 0)
                sql.Append("WITH\n").Append(string.Join(",\n", emitter._stages)).Append('\n');
            sql.Append("SELECT * FROM ").Append(result);
            return new SqlQuery(sql.ToString(), emitter._parameters);
        }

        private string EmitStage(PlanStage stage, string input)
        {
            return stage switch
            {
                ScanStage scan => EmitScan(scan.Table),
                FilterStage filter => AddStage($"SELECT * FROM {input} WHERE {EmitExpression(filter.Condition)}"),
                ProjectStage project => AddStage($"SELECT {string.Join(", ", project.Projections.Select(c => $"{EmitExpression(c.Expression)} AS {Quote(c.Name)}"))} FROM {input}"),
                ExtendStage extend => EmitExtend(extend, input),
                FunctionStage function => throw new NotSupportedException($"'{function.Function.Name}' cannot be translated to SQL"),
            };
        }

        private string EmitScan(TableDefinition table)
        {
            var mapping = _mapping.FindTable(table.Name) ?? throw new NotSupportedException($"Table '{table.Name}' has no SQL mapping");
            var columns = table.Columns.Select(column =>
            {
                var columnMapping = mapping.FindColumn(column.Name) ?? throw new NotSupportedException($"Column '{table.Name}.{column.Name}' has no SQL mapping");
                return $"{Quote(columnMapping.SqlName)} AS {Quote(column.Name)}";
            });
            return AddStage($"SELECT {string.Join(", ", columns)} FROM {Quote(mapping.SqlName)}");
        }

        private string EmitExtend(ExtendStage extend, string input)
        {
            var defined = extend.Projections.ToDictionary(c => c.Name, c => c.Expression);
            var output = extend.Columns ?? throw new NotSupportedException("Columns before 'extend' are unknown");
            var columns = output.Select(column => defined.TryGetValue(column.Name, out var expression)
                ? $"{EmitExpression(expression)} AS {Quote(column.Name)}"
                : Quote(column.Name));
            return AddStage($"SELECT {string.Join(", ", columns)} FROM {input}");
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
            var function = _model.FindFunction(call.Name.Text);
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
