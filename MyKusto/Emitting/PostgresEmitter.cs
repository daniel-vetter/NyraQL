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
                ScanStage scan => EmitScan(scan),
                FilterStage filter => AddStage($"SELECT * FROM {input} WHERE {EmitExpression(filter.Condition)}"),
                ProjectStage project => AddStage($"SELECT {string.Join(", ", project.Projections.Select(c => $"{EmitExpression(c.Expression)} AS {Quote(c.Name)}"))}{OrderSuffix} FROM {input}"),
                ExtendStage extend => EmitExtend(extend, input),
                SortStage sort => EmitSort(sort, input),
                TakeStage take => AddStage($"SELECT * FROM {input}{(_ordered ? $" ORDER BY {Quote(OrderColumn)}" : "")} LIMIT {take.Count.ToString(CultureInfo.InvariantCulture)}"),
                SummarizeStage summarize => EmitSummarize(summarize, input),
                JoinStage join => EmitJoin(join, input),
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

        private string EmitJoin(JoinStage join, string input)
        {
            var (inputColumns, ordered) = (_inputColumns, _ordered);
            var right = "";
            foreach (var stage in join.Right.Stages)
            {
                right = EmitStage(stage, right);
                _inputColumns = stage.Columns;
            }
            (_inputColumns, _ordered) = (inputColumns, ordered);

            var rightColumns = join.RightColumns.Select(c => $"r.{Quote(c.RightName)} AS {Quote(c.OutputName)}");
            var condition = string.Join(" AND ", join.Keys.Select(k => $"l.{Quote(k.Left)} = r.{Quote(k.Right)}"));
            return AddStage($"SELECT l.*, {string.Join(", ", rightColumns)} FROM {input} l {(join.IsLeft ? "LEFT JOIN" : "JOIN")} {right} r ON {condition}");
        }

        private string EmitSummarize(SummarizeStage summarize, string input)
        {
            var columns = summarize.Groups.Concat(summarize.Aggregations).Select(c => $"{EmitExpression(c.Expression)} AS {Quote(c.Name)}");
            var groupBy = summarize.Groups.Count == 0 ? "" : " GROUP BY " + string.Join(", ", Enumerable.Range(1, summarize.Groups.Count));
            _ordered = false;
            return AddStage($"SELECT {string.Join(", ", columns)} FROM {input}{groupBy}");
        }

        private ScalarType TypeOf(ExpressionNode expression) => Types.Infer(_model, Types.ColumnsOf(_inputColumns), expression);

        private string EmitScan(ScanStage scan)
        {
            var table = scan.Table;
            var mapping = _mapping.FindTable(table.Name) ?? throw new NotSupportedException($"Table '{table.Name}' has no SQL mapping");
            var columns = scan.Columns!.Select(column =>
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
                BoolLiteralExpressionNode flag => flag.Value ? "TRUE" : "FALSE",
                NullLiteralExpressionNode => "NULL",
                ParameterReferenceNode parameter => AddParameter(new QueryParameterPlaceholder(parameter.Name)),
                InExpressionNode @in => $"({EmitExpression(@in.Left)} {(@in.IsNegated ? "NOT IN" : "IN")} ({string.Join(", ", @in.Values.Expressions.Select(EmitExpression))}))",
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

        private static readonly Dictionary<FunctionDefinition, Func<SqlCall, string>> FunctionTranslations = new(ReferenceEqualityComparer.Instance)
        {
            [BuiltinFunctions.Strlen] = c => $"length({c["text"]})",
            [BuiltinFunctions.Substring] = c => c.Has("length")
                ? $"substr({c["text"]}, ({c["start"]}) + 1, {c["length"]})"
                : $"substr({c["text"]}, ({c["start"]}) + 1)",
            [BuiltinFunctions.Now] = _ => UtcNow,
            [BuiltinFunctions.Ago] = c => $"({UtcNow} - {c["value"]})",
            [BuiltinFunctions.Count] = _ => "count(*)",
            [BuiltinFunctions.Sum] = c => $"sum({c["value"]})",
            [BuiltinFunctions.Avg] = c => $"avg({c["value"]})",
            [BuiltinFunctions.Min] = c => $"min({c.Collated("value")})",
            [BuiltinFunctions.Max] = c => $"max({c.Collated("value")})",
            [BuiltinFunctions.DistinctCount] = c => $"count(DISTINCT {c["value"]})",
            [BuiltinFunctions.IsNull] = c => $"({c["value"]} IS NULL)",
            [BuiltinFunctions.IsNotNull] = c => $"({c["value"]} IS NOT NULL)",
            [BuiltinFunctions.IsEmpty] = c => $"(coalesce({c["value"]}, '') = '')",
            [BuiltinFunctions.IsNotEmpty] = c => $"(coalesce({c["value"]}, '') <> '')",
            [BuiltinFunctions.Coalesce] = c => $"coalesce({c["value"]}, {c["otherwise"]})",
            [BuiltinFunctions.Iff] = c => $"(CASE WHEN {c["condition"]} THEN {c["then"]} ELSE {c["else"]} END)",
            [BuiltinFunctions.ToLower] = c => $"lower({c["text"]})",
            [BuiltinFunctions.ToUpper] = c => $"upper({c["text"]})",
            [BuiltinFunctions.Trim] = c => $"btrim({c["text"]}, ' ')",
            [BuiltinFunctions.Replace] = c => $"replace({c["text"]}, {c["find"]}, {c["with"]})",
            [BuiltinFunctions.Round] = c => c.TypeOf("value") switch
            {
                ScalarType.Long => $"round(({c["value"]})::numeric, {c.Or("digits", "0")})::bigint",
                ScalarType.Real => $"round(({c["value"]})::numeric, {c.Or("digits", "0")})::double precision",
                _ => $"round({c["value"]}, {c.Or("digits", "0")})",
            },
            [BuiltinFunctions.Abs] = c => $"abs({c["value"]})",
            [BuiltinFunctions.ToStringFunction] = c => $"({c["value"]})::text",
            [BuiltinFunctions.ToLong] = c => c.TypeOf("value") == ScalarType.String ? $"btrim({c["value"]})::bigint" : $"({c["value"]})::bigint",
            [BuiltinFunctions.ToDecimal] = c => c.TypeOf("value") == ScalarType.String ? $"btrim({c["value"]})::numeric" : $"({c["value"]})::numeric",
            [BuiltinFunctions.ToReal] = c => c.TypeOf("value") == ScalarType.String ? $"btrim({c["value"]})::double precision" : $"({c["value"]})::double precision",
            [DateFunctions.Bin] = c => c.TypeOf("value") switch
            {
                ScalarType.DateTime => $"date_bin({c["size"]}, {c["value"]}, TIMESTAMP '1970-01-01')",
                ScalarType.Long when c.TypeOf("size") == ScalarType.Long => $"(floor(({c["value"]})::numeric / {c["size"]}) * {c["size"]})::bigint",
                ScalarType.Real or ScalarType.Long when c.TypeOf("size") == ScalarType.Real => $"(floor(({c["value"]})::double precision / {c["size"]}) * {c["size"]})",
                ScalarType.Real => $"(floor({c["value"]} / ({c["size"]})::double precision) * ({c["size"]})::double precision)",
                _ => $"(floor({c["value"]} / {c["size"]}) * {c["size"]})",
            },
            [DateFunctions.StartOfDay] = c => $"date_trunc('day', {c["value"]})",
            [DateFunctions.StartOfWeek] = c => $"date_trunc('week', {c["value"]})",
            [DateFunctions.StartOfMonth] = c => $"date_trunc('month', {c["value"]})",
            [DateFunctions.StartOfYear] = c => $"date_trunc('year', {c["value"]})",
            [DateFunctions.GetYear] = c => $"extract(year from {c["value"]})::bigint",
            [DateFunctions.GetMonth] = c => $"extract(month from {c["value"]})::bigint",
            [DateFunctions.DayOfMonth] = c => $"extract(day from {c["value"]})::bigint",
        };

        private const string UtcNow = "(now() AT TIME ZONE 'UTC')";

        private sealed record SqlCall(IReadOnlyDictionary<string, string> Arguments, IReadOnlyDictionary<string, ScalarType> Types)
        {
            public string this[string name] => Arguments[name];
            public bool Has(string name) => Arguments.ContainsKey(name);
            public string Or(string name, string fallback) => Arguments.GetValueOrDefault(name, fallback);
            public ScalarType TypeOf(string name) => Types.GetValueOrDefault(name, ScalarType.Unknown);
            public string Collated(string name) => TypeOf(name) == ScalarType.String ? this[name] + Collate : this[name];
        }

        private string EmitFunctionCall(FunctionCallExpressionNode call)
        {
            var function = _model.FindFunction(call.Name.Text);
            if (function == null || !FunctionTranslations.TryGetValue(function, out var translate))
                throw new NotSupportedException($"Function '{call.Name.Text}' cannot be translated to SQL");

            var arguments = FunctionArguments.Resolve(call, function).ToList();
            return translate(new SqlCall(
                arguments.ToDictionary(a => a.Name, a => EmitExpression(a.Value)),
                arguments.ToDictionary(a => a.Name, a => TypeOf(a.Value))));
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
