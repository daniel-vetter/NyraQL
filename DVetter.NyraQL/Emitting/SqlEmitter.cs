using System.Globalization;
using System.Text;

namespace DVetter.NyraQL
{
    internal sealed class SqlEmitter
    {
        private const string OrderColumn = "__nyraql_order";

        private readonly SqlDialect _dialect;
        private readonly LanguageModel _model;
        private readonly SqlMapping _mapping;
        private readonly List<string> _stages = [];
        private readonly List<object?> _parameters = [];
        private readonly List<string> _parameterNames = [];
        private readonly IReadOnlyDictionary<ExpressionNode, QueryPlan>? _subqueries;
        private readonly Dictionary<PipeExpressionNode, (string Source, string Column)> _emittedSubqueries = new(ReferenceEqualityComparer.Instance);
        private IReadOnlyList<ColumnDefinition>? _inputColumns;
        private bool _ordered;

        private readonly IReadOnlyDictionary<FunctionDefinition, Func<SqlCall, string>> _functions;

        private SqlEmitter(SqlDialect dialect, QueryPlan plan, SqlMapping mapping, IReadOnlyDictionary<FunctionDefinition, Func<SqlCall, string>> functions)
        {
            _functions = functions;
            _dialect = dialect;
            _model = plan.Model;
            _mapping = mapping;
            _subqueries = plan.Subqueries;
        }

        public static SqlQuery Emit(SqlDialect dialect, QueryPlan plan, SqlMapping mapping, IReadOnlyDictionary<FunctionDefinition, Func<SqlCall, string>>? functions = null)
        {
            var emitter = new SqlEmitter(dialect, plan, mapping, functions ?? dialect.Functions);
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
            return new SqlQuery(sql.ToString(), emitter._parameters, emitter._parameterNames.Count == 0 ? null : emitter._parameterNames, dialect.ConvertValue);
        }

        private string OrderSuffix => _ordered ? $", {Quote(OrderColumn)}" : "";

        private string EmitStage(PlanStage stage, string input)
        {
            return stage switch
            {
                ScanStage scan => EmitScan(scan),
                FilterStage filter => AddStage($"SELECT * FROM {input} WHERE {EmitExpression(filter.Condition, positive: true)}"),
                ProjectStage project => AddStage($"SELECT {string.Join(", ", project.Projections.Select(c => $"{EmitExpression(c.Expression)} AS {Quote(c.Name)}"))}{OrderSuffix} FROM {input}"),
                ExtendStage extend => EmitExtend(extend, input),
                SortStage sort => EmitSort(sort, input),
                TakeStage take => AddStage($"SELECT * FROM {input}{(_ordered ? $" ORDER BY {Quote(OrderColumn)}" : "")} LIMIT {take.Count.ToString(CultureInfo.InvariantCulture)}{(take.Offset > 0 ? $" OFFSET {take.Offset.ToString(CultureInfo.InvariantCulture)}" : "")}"),
                SummarizeStage summarize => EmitSummarize(summarize, input),
                JoinStage join => EmitJoin(join, input),
                UnionStage union => EmitUnion(union, input),
                FunctionStage function => throw new NotSupportedException($"'{function.Function.Name}' cannot be translated to SQL"),
                EvaluateStage => throw new NotSupportedException("A value cannot be translated to SQL"),
            };
        }

        private string EmitScan(ScanStage scan)
        {
            var table = scan.Table;
            var mapping = _mapping.FindTable(table.Name) ?? throw new NotSupportedException($"Table '{table.Name}' has no SQL mapping");
            var columns = scan.Columns!.Select(column =>
            {
                var columnMapping = mapping.FindColumn(column.Name) ?? throw new NotSupportedException($"Column '{table.Name}.{column.Name}' has no SQL mapping");
                return $"{_dialect.ScanColumn(Quote(columnMapping.SqlName), columnMapping)} AS {Quote(column.Name)}";
            });
            var source = mapping.Sql == null
                ? Quote(mapping.SqlName!)
                : $"({SqlTemplate.Render(mapping.Sql, name => AddParameter(new ContextValuePlaceholder(name)))}) AS {Quote(table.Name)}";
            _ordered = false;
            return AddStage($"SELECT {string.Join(", ", columns)} FROM {source}");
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

        private string EmitSort(SortStage sort, string input)
        {
            var visible = sort.Columns ?? throw new NotSupportedException("Columns before 'sort' are unknown");
            var keys = sort.Keys.Select(k =>
                $"{EmitExpression(k.Expression)}{(k.Type == DataType.String ? _dialect.Collate : "")} {(k.Descending ? "DESC NULLS FIRST" : "ASC NULLS LAST")}");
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
            var selected = string.Join(", ", ["l.*", .. rightColumns]);
            return AddStage($"SELECT {selected} FROM {input} l {(join.IsLeft ? "LEFT JOIN" : "JOIN")} {right} r ON {condition}");
        }

        private string EmitUnion(UnionStage union, string input)
        {
            var inputColumns = _inputColumns;
            var right = "";
            foreach (var stage in union.Right.Stages)
            {
                right = EmitStage(stage, right);
                _inputColumns = stage.Columns;
            }
            var rightColumns = _inputColumns ?? throw new NotSupportedException("The columns of the unioned table are unknown");
            _inputColumns = inputColumns;

            var output = union.Columns ?? throw new NotSupportedException("The columns of 'union' are unknown");
            string Select(IReadOnlyList<ColumnDefinition> available) => string.Join(", ", output.Select(c =>
                available.Any(a => a.Name == c.Name) ? Quote(c.Name) : $"{_dialect.TypedNull(c.Type)} AS {Quote(c.Name)}"));
            _ordered = false;
            return AddStage($"SELECT {Select(union.LeftColumns)} FROM {input} UNION ALL SELECT {Select(rightColumns)} FROM {right}");
        }

        private string EmitSummarize(SummarizeStage summarize, string input)
        {
            var columns = summarize.Groups.Concat(summarize.Aggregations).Select(c => $"{EmitExpression(c.Expression)} AS {Quote(c.Name)}");
            var groupBy = summarize.Groups.Count == 0 ? "" : " GROUP BY " + string.Join(", ", Enumerable.Range(1, summarize.Groups.Count));
            _ordered = false;
            return AddStage($"SELECT {string.Join(", ", columns)} FROM {input}{groupBy}");
        }

        private ScalarType TypeOf(ExpressionNode expression) => Types.Infer(_model, Types.ColumnsOf(_inputColumns), expression);

        private string EmitExpression(ExpressionNode expression) => EmitExpression(expression, positive: false);

        private string EmitExpression(ExpressionNode expression, bool positive)
        {
            if (!_dialect.CanTranslate(expression))
                throw new NotSupportedException($"This expression cannot be translated to {_dialect.Name}");

            return expression switch
            {
                NumberLiteralExpressionNode number => number.Token.Text,
                StringLiteralExpressionNode text => AddParameter(Literals.Unescape(text.Token.Text)),
                BoolLiteralExpressionNode flag => _dialect.Bool(flag.Value),
                NullLiteralExpressionNode => "NULL",
                ParameterReferenceNode parameter => AddParameter(new QueryParameterPlaceholder(parameter.Name)),
                InExpressionNode @in => EmitIn(@in, positive),
                TimeSpanLiteralExpressionNode timeSpan => _dialect.Interval(Literals.ParseTimeSpan(timeSpan.Token.Text)),
                DateTimeLiteralExpressionNode dateTime => _dialect.Timestamp(Literals.ParseDateTime(dateTime.Value.Text) ?? throw new NotSupportedException("Invalid date")),
                NegateExpressionNode negate => $"(-{EmitExpression(negate.Operand)})",
                NameReferenceNode column => Quote(column.Identifier.Text),
                ParenthesizedExpressionNode parenthesized => $"({EmitExpression(parenthesized.Expression, positive)})",
                NotExpressionNode not => $"(NOT {EmitExpression(not.Operand)})",
                FunctionCallExpressionNode call => EmitFunctionCall(call),
                BinaryExpressionNode binary => EmitBinary(binary, positive),
                PipeExpressionNode => throw new NotSupportedException("Subqueries are only allowed in 'in'"),
                MissingExpressionNode => throw new NotSupportedException("The query contains errors"),
            };
        }

        private string EmitIn(InExpressionNode @in, bool positive)
        {
            var left = EmitExpression(@in.Left);
            string? matches;
            string? nullCheck;
            if (QueryPlanner.GetSubquery(@in) is { } subquery)
            {
                var (source, column) = EmitSubquery(subquery);
                matches = $"{left} IN (SELECT {column} FROM {source})";
                nullCheck = $"EXISTS (SELECT 1 FROM {source} WHERE {column} IS NULL)";
            }
            else
            {
                var values = @in.Values.Expressions.Where(v => v is not NullLiteralExpressionNode).Select(v => (Node: v, Sql: EmitExpression(v))).ToList();
                matches = values.Count == 0 ? null : $"{left} IN ({string.Join(", ", values.Select(v => v.Sql))})";
                var mayBeNull = values.Where(v => !IsNeverNull(v.Node)).Select(v => $"{v.Sql} IS NULL").ToList();
                nullCheck = @in.Values.Expressions.Any(v => v is NullLiteralExpressionNode) ? _dialect.Bool(true)
                    : mayBeNull.Count == 0 ? null
                    : string.Join(" OR ", mayBeNull);
            }

            var direct = positive && !@in.IsNegated;
            var parts = new List<string>();
            if (matches != null)
                parts.Add(direct ? $"({matches})" : $"COALESCE({matches}, {_dialect.Bool(false)})");
            if (nullCheck != null)
                parts.Add(nullCheck == _dialect.Bool(true) ? $"({left} IS NULL)" : $"({left} IS NULL AND ({nullCheck}))");
            var result = parts.Count == 0 ? _dialect.Bool(false) : $"({string.Join(" OR ", parts)})";
            return @in.IsNegated ? $"(NOT {result})" : result;
        }

        private string EmitEquality(BinaryExpressionNode binary, bool positive)
        {
            var negated = binary is NotEqualsExpressionNode or CaseInsensitiveNotEqualsExpressionNode;
            var caseInsensitive = binary is CaseInsensitiveEqualsExpressionNode or CaseInsensitiveNotEqualsExpressionNode;
            var (leftNull, rightNull) = (binary.Left is NullLiteralExpressionNode, binary.Right is NullLiteralExpressionNode);
            if (leftNull && rightNull)
                return _dialect.Bool(!negated);
            if (leftNull || rightNull)
                return $"({EmitExpression(leftNull ? binary.Right : binary.Left)} IS {(negated ? "NOT " : "")}NULL)";

            var left = EmitExpression(binary.Left);
            var right = EmitExpression(binary.Right);
            if (caseInsensitive)
                (left, right) = ($"lower({left})", $"lower({right})");
            if (negated)
                return _dialect.NullSafeNotEquals(left, right);
            if (!positive)
                return _dialect.NullSafeEquals(left, right);
            return IsNeverNull(binary.Left) || IsNeverNull(binary.Right)
                ? $"({left} = {right})"
                : $"(({left} = {right}) OR ({left} IS NULL AND {right} IS NULL))";
        }

        private static bool IsNeverNull(ExpressionNode expression) => expression switch
        {
            NumberLiteralExpressionNode or StringLiteralExpressionNode or BoolLiteralExpressionNode or TimeSpanLiteralExpressionNode or DateTimeLiteralExpressionNode => true,
            ParenthesizedExpressionNode parenthesized => IsNeverNull(parenthesized.Expression),
            NegateExpressionNode negate => IsNeverNull(negate.Operand),
            _ => false,
        };

        private (string Source, string Column) EmitSubquery(PipeExpressionNode pipe)
        {
            if (_emittedSubqueries.TryGetValue(pipe, out var emitted))
                return emitted;
            if (_subqueries == null || !_subqueries.TryGetValue(pipe, out var plan))
                throw new NotSupportedException("The subquery has no plan");

            var (inputColumns, ordered) = (_inputColumns, _ordered);
            var source = "";
            foreach (var stage in plan.Stages)
            {
                source = EmitStage(stage, source);
                _inputColumns = stage.Columns;
            }
            var column = _inputColumns is [var single] ? single : throw new NotSupportedException("A subquery in 'in' must return exactly one column");
            (_inputColumns, _ordered) = (inputColumns, ordered);
            return _emittedSubqueries[pipe] = (source, Quote(column.Name));
        }

        private string EmitBinary(BinaryExpressionNode binary, bool positive)
        {
            if (binary is EqualsExpressionNode or NotEqualsExpressionNode or CaseInsensitiveEqualsExpressionNode or CaseInsensitiveNotEqualsExpressionNode)
                return EmitEquality(binary, positive);

            var logical = positive && binary is AndExpressionNode or OrExpressionNode;
            var left = EmitExpression(binary.Left, logical);
            var right = EmitExpression(binary.Right, logical);
            var leftType = TypeOf(binary.Left);
            var rightType = TypeOf(binary.Right);
            if (_dialect.Collate.Length > 0 && binary is LessThanExpressionNode or LessThanOrEqualExpressionNode or GreaterThanExpressionNode or GreaterThanOrEqualExpressionNode)
            {
                if (binary.Left is not StringLiteralExpressionNode && leftType == DataType.String)
                    left += _dialect.Collate;
                else if (binary.Right is not StringLiteralExpressionNode && rightType == DataType.String)
                    right += _dialect.Collate;
            }
            return _dialect.Binary(binary, left, right, leftType, rightType);
        }

        private string EmitFunctionCall(FunctionCallExpressionNode call)
        {
            var function = _model.FindFunction(call.Name.Text);
            if (function == null || !_functions.TryGetValue(function, out var translate))
                throw new NotSupportedException($"Function '{call.Name.Text}' cannot be translated to {_dialect.Name}");

            var arguments = FunctionArguments.Resolve(call, function).ToList();
            return translate(new SqlCall(
                arguments.ToDictionary(a => a.Name, a => new Lazy<string>(() => EmitExpression(a.Value))),
                arguments.ToDictionary(a => a.Name, a => TypeOf(a.Value)),
                _dialect.Collate,
                arguments.Where(a => a.Value is StringLiteralExpressionNode).ToDictionary(a => a.Name, a => Literals.Unescape(((StringLiteralExpressionNode)a.Value).Token.Text))));
        }

        private string AddStage(string select)
        {
            var name = $"s{_stages.Count}";
            _stages.Add($"{name} AS ({select})");
            return name;
        }

        private string AddParameter(object? value)
        {
            _parameters.Add(value is QueryParameterPlaceholder or ContextValuePlaceholder ? value : _dialect.ConvertValue(value));
            if (_dialect.ParameterName(_parameters.Count) is { } name)
                _parameterNames.Add(name);
            return _dialect.ParameterReference(_parameters.Count);
        }

        public static string Quote(string identifier) => "\"" + identifier.Replace("\"", "\"\"") + "\"";
    }
}
