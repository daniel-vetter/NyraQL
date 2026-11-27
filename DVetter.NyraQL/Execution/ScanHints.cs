namespace DVetter.NyraQL
{
    internal static class ScanHints
    {
        public static async ValueTask<ScanRequest> BuildAsync(ScanStage scan, IEnumerable<FilterStage> filters, ExpressionEvaluator evaluator, CancellationToken cancellationToken)
        {
            var columns = (scan.Columns ?? scan.Table.Columns).Select(c => c.Name).ToList();
            var result = new List<SourceFilter>();
            foreach (var condition in filters.SelectMany(f => GetConjuncts(f.Condition)))
            {
                if (await TryCreateAsync(condition, columns, evaluator, cancellationToken) is { } filter)
                    result.Add(filter);
            }
            return new ScanRequest(columns, result);
        }

        private static IEnumerable<ExpressionNode> GetConjuncts(ExpressionNode condition) => condition switch
        {
            ParenthesizedExpressionNode parenthesized => GetConjuncts(parenthesized.Expression),
            AndExpressionNode and => GetConjuncts(and.Left).Concat(GetConjuncts(and.Right)),
            _ => [condition],
        };

        private static async ValueTask<SourceFilter?> TryCreateAsync(ExpressionNode condition, IReadOnlyList<string> columns, ExpressionEvaluator evaluator, CancellationToken cancellationToken)
        {
            switch (condition)
            {
                case InExpressionNode { IsNegated: false } @in when GetColumn(@in.Left, columns) is { } column && QueryPlanner.GetSubquery(@in) == null:
                {
                    if (!@in.Values.Expressions.All(v => IsConstant(v, evaluator.Model)))
                        return null;
                    var values = new List<object?>();
                    foreach (var value in @in.Values.Expressions)
                    {
                        var (success, evaluated) = await TryEvaluateAsync(value, evaluator, cancellationToken);
                        if (!success)
                            return null;
                        values.Add(evaluated);
                    }
                    return new SourceFilter(column, FilterOperator.In, null, values);
                }
                case BinaryExpressionNode binary when GetOperator(binary) is { } op:
                {
                    if (GetColumn(binary.Left, columns) is { } left && IsConstant(binary.Right, evaluator.Model))
                    {
                        var (success, value) = await TryEvaluateAsync(binary.Right, evaluator, cancellationToken);
                        return success ? new SourceFilter(left, op, value) : null;
                    }
                    if (GetColumn(binary.Right, columns) is { } right && IsConstant(binary.Left, evaluator.Model))
                    {
                        var (success, value) = await TryEvaluateAsync(binary.Left, evaluator, cancellationToken);
                        return success ? new SourceFilter(right, Flip(op), value) : null;
                    }
                    return null;
                }
                default:
                    return null;
            }
        }

        private static FilterOperator? GetOperator(BinaryExpressionNode binary) => binary switch
        {
            EqualsExpressionNode => FilterOperator.Equal,
            NotEqualsExpressionNode => FilterOperator.NotEqual,
            LessThanExpressionNode => FilterOperator.LessThan,
            LessThanOrEqualExpressionNode => FilterOperator.LessThanOrEqual,
            GreaterThanExpressionNode => FilterOperator.GreaterThan,
            GreaterThanOrEqualExpressionNode => FilterOperator.GreaterThanOrEqual,
            _ => null,
        };

        private static FilterOperator Flip(FilterOperator op) => op switch
        {
            FilterOperator.LessThan => FilterOperator.GreaterThan,
            FilterOperator.LessThanOrEqual => FilterOperator.GreaterThanOrEqual,
            FilterOperator.GreaterThan => FilterOperator.LessThan,
            FilterOperator.GreaterThanOrEqual => FilterOperator.LessThanOrEqual,
            _ => op,
        };

        private static string? GetColumn(ExpressionNode expression, IReadOnlyList<string> columns) => expression switch
        {
            ParenthesizedExpressionNode parenthesized => GetColumn(parenthesized.Expression, columns),
            NameReferenceNode name when columns.Contains(name.Identifier.Text) => name.Identifier.Text,
            _ => null,
        };

        private static bool IsConstant(SyntaxNode node, LanguageModel model) => node switch
        {
            NameReferenceNode or PipeExpressionNode or InExpressionNode or MissingExpressionNode => false,
            FunctionCallExpressionNode call when !IsBuiltin(call, model) => false,
            _ => node.GetChildren().All(child => IsConstant(child, model)),
        };

        private static bool IsBuiltin(FunctionCallExpressionNode call, LanguageModel model) =>
            model.FindFunction(call.Name.Text) is { IsAggregate: false } function && BuiltinFunctions.All.Any(b => ReferenceEquals(b, function));

        private static async ValueTask<(bool Success, object? Value)> TryEvaluateAsync(ExpressionNode expression, ExpressionEvaluator evaluator, CancellationToken cancellationToken)
        {
            try
            {
                return (true, await evaluator.EvaluateAsync(expression, null, null, cancellationToken));
            }
            catch (QueryRuntimeException)
            {
                return (false, null);
            }
        }
    }
}
