using System.Globalization;
using System.Text;

namespace MyKusto
{
    public sealed class PostgresEmitter
    {
        private const string OrderColumn = "__mykusto_order";
        private const string Collate = " COLLATE \"C\"";

        private readonly LanguageModel _model;
        private readonly SqlMapping _mapping;
        private readonly List<string> _stages = [];
        private readonly List<object?> _parameters = [];
        private IReadOnlyList<ColumnDefinition>? _inputColumns;
        private bool _ordered;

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
            {
                result = emitter.EmitStage(stage, result);
                emitter._inputColumns = stage.Columns;
            }

            var sql = new StringBuilder();
            if (emitter._stages.Count > 0)
                sql.Append("WITH\n").Append(string.Join(",\n", emitter._stages)).Append('\n');
            if (emitter._ordered && plan.Stages[^1].Columns is { } columns)
                sql.Append($"SELECT {string.Join(", ", columns.Select(c => Quote(c.Name)))} FROM {result} ORDER BY {Quote(OrderColumn)}");
            else
                sql.Append("SELECT * FROM ").Append(result);
            return new SqlQuery(sql.ToString(), emitter._parameters);
        }

        private string OrderSuffix => _ordered ? $", {Quote(OrderColumn)}" : "";

        private string EmitStage(PlanStage stage, string input)
        {
            return stage switch
            {
                ScanStage scan => EmitScan(scan.Table),
                FilterStage filter => AddStage($"SELECT * FROM {input} WHERE {EmitExpression(filter.Condition)}"),
                ProjectStage project => AddStage($"SELECT {string.Join(", ", project.Projections.Select(c => $"{EmitExpression(c.Expression)} AS {Quote(c.Name)}"))}{OrderSuffix} FROM {input}"),
                ExtendStage extend => EmitExtend(extend, input),
                SortStage sort => EmitSort(sort, input),
                TakeStage take => AddStage($"SELECT * FROM {input}{(_ordered ? $" ORDER BY {Quote(OrderColumn)}" : "")} LIMIT {take.Count.ToString(CultureInfo.InvariantCulture)}"),
                SummarizeStage summarize => EmitSummarize(summarize, input),
                FunctionStage function => throw new NotSupportedException($"'{function.Function.Name}' cannot be translated to SQL"),
            };
        }

        private string EmitSort(SortStage sort, string input)
        {
            var visible = sort.Columns ?? throw new NotSupportedException("Columns before 'sort' are unknown");
            var keys = sort.Keys.Select(k =>
                $"{EmitExpression(k.Expression)}{(k.Type == ScalarType.String ? Collate : "")} {(k.Descending ? "DESC NULLS FIRST" : "ASC NULLS LAST")}");
            var tieBreaker = _ordered ? $", {Quote(OrderColumn)}" : "";
            _ordered = true;
            return AddStage($"SELECT {string.Join(", ", visible.Select(c => Quote(c.Name)))}, row_number() OVER (ORDER BY {string.Join(", ", keys)}{tieBreaker}) AS {Quote(OrderColumn)} FROM {input}");
        }

        private string EmitSummarize(SummarizeStage summarize, string input)
        {
            var columns = summarize.Groups.Concat(summarize.Aggregations).Select(c => $"{EmitExpression(c.Expression)} AS {Quote(c.Name)}");
            var groupBy = summarize.Groups.Count == 0 ? "" : " GROUP BY " + string.Join(", ", Enumerable.Range(1, summarize.Groups.Count));
            _ordered = false;
            return AddStage($"SELECT {string.Join(", ", columns)} FROM {input}{groupBy}");
        }

        private ScalarType TypeOf(ExpressionNode expression) => Types.Infer(_model, Types.ColumnsOf(_inputColumns), expression);

        private string EmitScan(TableDefinition table)
        {
            var mapping = _mapping.FindTable(table.Name) ?? throw new NotSupportedException($"Table '{table.Name}' has no SQL mapping");
            var columns = table.Columns.Select(column =>
            {
                var columnMapping = mapping.FindColumn(column.Name) ?? throw new NotSupportedException($"Column '{table.Name}.{column.Name}' has no SQL mapping");
                return $"{Quote(columnMapping.SqlName)} AS {Quote(column.Name)}";
            });
            _ordered = false;
            return AddStage($"SELECT {string.Join(", ", columns)} FROM {Quote(mapping.SqlName)}");
        }

        private string EmitExtend(ExtendStage extend, string input)
        {
            var defined = extend.Projections.ToDictionary(c => c.Name, c => c.Expression);
            var output = extend.Columns ?? throw new NotSupportedException("Columns before 'extend' are unknown");
            var columns = output.Select(column => defined.TryGetValue(column.Name, out var expression)
                ? $"{EmitExpression(expression)} AS {Quote(column.Name)}"
                : Quote(column.Name));
            return AddStage($"SELECT {string.Join(", ", columns)}{OrderSuffix} FROM {input}");
        }

        private string EmitExpression(ExpressionNode expression)
        {
            return expression switch
            {
                NumberLiteralExpressionNode number => number.Token.Text,
                StringLiteralExpressionNode text => AddParameter(Literals.Unescape(text.Token.Text)),
                TimeSpanLiteralExpressionNode timeSpan => EmitInterval(Literals.ParseTimeSpan(timeSpan.Token.Text)),
                DateTimeLiteralExpressionNode dateTime => EmitTimestamp(Literals.ParseDateTime(dateTime.Value.Text) ?? throw new NotSupportedException("Invalid date")),
                NegateExpressionNode negate => $"(-{EmitExpression(negate.Operand)})",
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
            if (binary is LessThanExpressionNode or LessThanOrEqualExpressionNode or GreaterThanExpressionNode or GreaterThanOrEqualExpressionNode)
            {
                if (binary.Left is not StringLiteralExpressionNode && TypeOf(binary.Left) == ScalarType.String)
                    left += Collate;
                else if (binary.Right is not StringLiteralExpressionNode && TypeOf(binary.Right) == ScalarType.String)
                    right += Collate;
            }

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
            [BuiltinFunctions.Now] = _ => UtcNow,
            [BuiltinFunctions.Ago] = a => $"({UtcNow} - {a["value"]})",
            [BuiltinFunctions.Count] = _ => "count(*)",
            [BuiltinFunctions.Sum] = a => $"sum({a["value"]})",
            [BuiltinFunctions.Avg] = a => $"avg({a["value"]})",
            [BuiltinFunctions.Min] = a => $"min({a["value"]})",
            [BuiltinFunctions.Max] = a => $"max({a["value"]})",
            [BuiltinFunctions.DistinctCount] = a => $"count(DISTINCT {a["value"]})",
        };

        private const string UtcNow = "(now() AT TIME ZONE 'UTC')";

        private string EmitFunctionCall(FunctionCallExpressionNode call)
        {
            var function = _model.FindFunction(call.Name.Text);
            if (function == null || !FunctionTranslations.TryGetValue(function, out var translate))
                throw new NotSupportedException($"Function '{call.Name.Text}' cannot be translated to SQL");

            var arguments = FunctionArguments.Resolve(call, function).ToDictionary(
                a => a.Name,
                a => EmitExpression(a.Value) + (function.IsAggregate && function != BuiltinFunctions.DistinctCount && TypeOf(a.Value) == ScalarType.String ? Collate : ""));
            return translate(arguments);
        }

        private static string EmitInterval(TimeSpan value) =>
            $"INTERVAL '{(value.Ticks / (decimal)TimeSpan.TicksPerSecond).ToString(CultureInfo.InvariantCulture)} seconds'";

        private static string EmitTimestamp(DateTime value) =>
            $"TIMESTAMP '{value.ToString("yyyy-MM-dd HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture).TrimEnd('.')}'";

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
    }
}
