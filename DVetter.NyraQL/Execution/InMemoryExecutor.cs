using System.Runtime.CompilerServices;

namespace DVetter.NyraQL
{
    public static class InMemoryExecutor
    {
        public static async ValueTask<object?> ExecuteAsync(LanguageModel model, IReadOnlyList<PlanStage> stages, object? input, Func<TableDefinition, TableStream>? tables = null, CancellationToken cancellationToken = default, IReadOnlyDictionary<string, object?>? parameters = null, Func<QueryPlan, CancellationToken, ValueTask<object?>>? subquery = null, IReadOnlyDictionary<ExpressionNode, QueryPlan>? subqueries = null) =>
            await ExecuteAsync(model, stages, input, tables, null, cancellationToken, parameters, subquery, subqueries);

        internal static async ValueTask<object?> ExecuteAsync(LanguageModel model, IReadOnlyList<PlanStage> stages, object? input, Func<TableDefinition, TableStream>? tables, Func<TableDefinition, ScanRequest, TableStream>? scan, CancellationToken cancellationToken, IReadOnlyDictionary<string, object?>? parameters, Func<QueryPlan, CancellationToken, ValueTask<object?>>? subquery, IReadOnlyDictionary<ExpressionNode, QueryPlan>? subqueries)
        {
            subquery ??= (plan, token) => ExecuteAsync(model, plan.Stages, null, tables, scan, token, parameters, null, plan.Subqueries);
            var values = await LoadSubqueriesAsync(stages, subqueries, subquery, cancellationToken);
            var evaluator = new ExpressionEvaluator(model, parameters, values);
            var current = input;
            for (var i = 0; i < stages.Count; i++)
            {
                if (stages[i] is ScanStage scanStage && scan != null)
                {
                    var filters = stages.Skip(i + 1).TakeWhile(s => s is FilterStage).Cast<FilterStage>();
                    var request = await ScanHints.BuildAsync(scanStage, filters, evaluator, cancellationToken);
                    current = Project(scanStage, scan(scanStage.Table, request));
                    continue;
                }
                current = await ExecuteStageAsync(evaluator, stages[i], current, tables, subquery, cancellationToken);
            }
            return current;
        }

        private static async ValueTask<IReadOnlyDictionary<ExpressionNode, TableData>?> LoadSubqueriesAsync(IReadOnlyList<PlanStage> stages, IReadOnlyDictionary<ExpressionNode, QueryPlan>? subqueries, Func<QueryPlan, CancellationToken, ValueTask<object?>> subquery, CancellationToken cancellationToken)
        {
            if (subqueries == null || subqueries.Count == 0)
                return null;

            var result = new Dictionary<ExpressionNode, TableData>(ReferenceEqualityComparer.Instance);
            foreach (var expression in stages.SelectMany(GetExpressions).SelectMany(e => GetSubqueries(e, subqueries)))
            {
                if (result.ContainsKey(expression))
                    continue;
                var table = await subquery(subqueries[expression], cancellationToken) as TableStream ?? throw new InvalidOperationException("The subquery must return a table");
                result[expression] = await table.ToTableDataAsync(cancellationToken);
            }
            return result;
        }

        private static IEnumerable<SyntaxNode> GetExpressions(PlanStage stage) => stage switch
        {
            FilterStage filter => [filter.Condition],
            ProjectStage project => project.Projections.Select(c => c.Expression),
            ExtendStage extend => extend.Projections.Select(c => c.Expression),
            SortStage sort => sort.Keys.Select(k => k.Expression),
            SummarizeStage summarize => summarize.Groups.Concat(summarize.Aggregations).Select(c => c.Expression),
            FunctionStage function => [function.Call],
            EvaluateStage evaluate => [evaluate.Expression],
            ScanStage or TakeStage or JoinStage or UnionStage => [],
        };

        private static IEnumerable<ExpressionNode> GetSubqueries(SyntaxNode node, IReadOnlyDictionary<ExpressionNode, QueryPlan> subqueries)
        {
            if (node is ExpressionNode expression && subqueries.ContainsKey(expression))
            {
                yield return expression;
                yield break;
            }
            if (node is PipeExpressionNode)
                yield break;
            foreach (var child in node.GetChildren())
            {
                foreach (var nested in GetSubqueries(child, subqueries))
                    yield return nested;
            }
        }

        private static async ValueTask<object?> ExecuteStageAsync(ExpressionEvaluator evaluator, PlanStage stage, object? input, Func<TableDefinition, TableStream>? tables, Func<QueryPlan, CancellationToken, ValueTask<object?>> subquery, CancellationToken cancellationToken)
        {
            switch (stage)
            {
                case ScanStage scan:
                {
                    var source = tables ?? throw new InvalidOperationException($"No data for table '{scan.Table.Name}'");
                    return Project(scan, source(scan.Table));
                }
                case FilterStage filter:
                {
                    var table = AsTable(input);
                    return new TableStream(table.Columns, FilterAsync(evaluator, filter, table, cancellationToken));
                }
                case ProjectStage project:
                {
                    var table = AsTable(input);
                    var expressions = project.Projections.Select(c => (ExpressionNode?)c.Expression).ToList();
                    return new TableStream(RequireColumns(stage), SelectAsync(evaluator, expressions, table, [], cancellationToken));
                }
                case ExtendStage extend:
                {
                    var table = AsTable(input);
                    var columns = RequireColumns(stage);
                    var defined = extend.Projections.ToDictionary(c => c.Name, c => c.Expression);
                    var expressions = columns.Select(c => defined.GetValueOrDefault(c.Name)).ToList();
                    var copied = columns.Select(c => defined.ContainsKey(c.Name) ? -1 : TableStream.GetOrdinal(table.Columns, c.Name)).ToArray();
                    return new TableStream(columns, SelectAsync(evaluator, expressions, table, copied, cancellationToken));
                }
                case FunctionStage function:
                {
                    var result = await evaluator.CallAsync(function.Call, function.Function.HasTableInput ? AsTable(input) : null, null, null, cancellationToken);
                    if (result is TableData data)
                        result = data.ToStream();
                    if (function.OutputType is TableType expected)
                    {
                        if (result is not TableStream stream)
                            throw new InvalidOperationException($"Function '{function.Function.Name}' must return a table");
                        if (expected.Columns != null)
                            CheckSchema(stream.Columns, expected.Columns, $"function '{function.Function.Name}'");
                    }
                    return result;
                }
                case EvaluateStage evaluate:
                    return await evaluator.EvaluateAsync(evaluate.Expression, null, null, cancellationToken);
                case SortStage sort:
                {
                    var table = AsTable(input);
                    return new TableStream(table.Columns, SortAsync(evaluator, sort, table, cancellationToken));
                }
                case TakeStage take:
                {
                    var table = AsTable(input);
                    return new TableStream(table.Columns, TakeAsync(table, take.Count, take.Offset, cancellationToken));
                }
                case SummarizeStage summarize:
                {
                    var table = AsTable(input);
                    return new TableStream(RequireColumns(stage), Aggregation.SummarizeAsync(evaluator, summarize, table, cancellationToken));
                }
                case UnionStage union:
                {
                    var table = AsTable(input);
                    return new TableStream(RequireColumns(stage), UnionAsync(table, token => subquery(union.Right, token), RequireColumns(stage), cancellationToken));
                }
                case JoinStage join:
                {
                    var table = AsTable(input);
                    return new TableStream(RequireColumns(stage), JoinAsync(join, table, token => subquery(join.Right, token), cancellationToken));
                }
            }
            throw new InvalidOperationException($"Unknown stage '{stage.GetType().Name}'");
        }

        private static async IAsyncEnumerable<IReadOnlyList<object?>> UnionAsync(TableStream left, Func<CancellationToken, ValueTask<object?>> loadRight, IReadOnlyList<ColumnDefinition> columns, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await foreach (var row in Arrange(left, columns, cancellationToken))
                yield return row;
            var right = await loadRight(cancellationToken) as TableStream ?? throw new InvalidOperationException("The unioned query must return a table");
            await foreach (var row in Arrange(right, columns, cancellationToken))
                yield return row;
        }

        private static async IAsyncEnumerable<IReadOnlyList<object?>> Arrange(TableStream input, IReadOnlyList<ColumnDefinition> columns, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var ordinals = columns.Select(c => input.Columns.ToList().FindIndex(i => i.Name == c.Name)).ToArray();
            await foreach (var row in input.Rows.WithCancellation(cancellationToken))
            {
                cancellationToken.ThrowIfCancellationRequested();
                yield return ordinals.Select(i => i < 0 ? null : row[i]).ToArray();
            }
        }

        private static async IAsyncEnumerable<IReadOnlyList<object?>> JoinAsync(JoinStage join, TableStream left, Func<CancellationToken, ValueTask<object?>> loadRight, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var right = await TableStream.MaterializeAsync(await loadRight(cancellationToken), cancellationToken) as TableData
                ?? throw new InvalidOperationException("The joined query must return a table");
            var rightKeys = join.Keys.Select(k => right.GetOrdinal(k.Right)).ToArray();
            var rightOutput = join.RightColumns.Select(c => right.GetOrdinal(c.RightName)).ToArray();
            var lookup = new Dictionary<object?[], List<IReadOnlyList<object?>>>(KeyComparer.Instance);
            foreach (var row in right.Rows)
            {
                var key = rightKeys.Select(i => row[i]).ToArray();
                if (key.Any(value => value == null))
                    continue;
                if (!lookup.TryGetValue(key, out var matches))
                    lookup[key] = matches = [];
                matches.Add(row);
            }

            var leftKeys = join.Keys.Select(k => TableStream.GetOrdinal(left.Columns, k.Left)).ToArray();
            var missing = new object?[rightOutput.Length];
            await foreach (var row in left.Rows.WithCancellation(cancellationToken))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var key = leftKeys.Select(i => row[i]).ToArray();
                if (!key.Any(value => value == null) && lookup.TryGetValue(key, out var matches))
                {
                    foreach (var match in matches)
                        yield return [.. row, .. rightOutput.Select(i => match[i])];
                }
                else if (join.IsLeft)
                {
                    yield return [.. row, .. missing];
                }
            }
        }

        private static async IAsyncEnumerable<IReadOnlyList<object?>> SortAsync(ExpressionEvaluator evaluator, SortStage sort, TableStream input, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var rows = new List<(IReadOnlyList<object?> Row, object?[] Keys)>();
            await foreach (var row in input.Rows.WithCancellation(cancellationToken))
            {
                var keys = new object?[sort.Keys.Count];
                for (var i = 0; i < keys.Length; i++)
                    keys[i] = await evaluator.EvaluateAsync(sort.Keys[i].Expression, input.Columns, row, cancellationToken);
                rows.Add((row, keys));
            }

            foreach (var (row, _) in rows.OrderBy(r => r.Keys, Comparer<object?[]>.Create((a, b) => CompareKeys(sort.Keys, a, b))))
                yield return row;
        }

        private static int CompareKeys(IReadOnlyList<SortKey> keys, object?[] left, object?[] right)
        {
            for (var i = 0; i < keys.Count; i++)
            {
                var result = (left[i], right[i]) switch
                {
                    (null, null) => 0,
                    (null, _) => 1,
                    (_, null) => -1,
                    var (a, b) => ExpressionEvaluator.CompareValues(a, b),
                };
                if (result != 0)
                    return keys[i].Descending ? -result : result;
            }
            return 0;
        }

        private static async IAsyncEnumerable<IReadOnlyList<object?>> TakeAsync(TableStream input, long count, long offset, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            if (count <= 0)
                yield break;

            var skipped = 0L;
            var taken = 0L;
            await foreach (var row in input.Rows.WithCancellation(cancellationToken))
            {
                if (skipped < offset)
                {
                    skipped++;
                    continue;
                }
                yield return row;
                if (++taken >= count)
                    yield break;
            }
        }

        private static async IAsyncEnumerable<IReadOnlyList<object?>> FilterAsync(ExpressionEvaluator evaluator, FilterStage filter, TableStream input, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await foreach (var row in input.Rows.WithCancellation(cancellationToken))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (await evaluator.EvaluateAsync(filter.Condition, input.Columns, row, cancellationToken) is true)
                    yield return row;
            }
        }

        private static async IAsyncEnumerable<IReadOnlyList<object?>> SelectAsync(ExpressionEvaluator evaluator, IReadOnlyList<ExpressionNode?> expressions, TableStream input, int[] copied, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await foreach (var row in input.Rows.WithCancellation(cancellationToken))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var result = new object?[expressions.Count];
                for (var i = 0; i < expressions.Count; i++)
                {
                    result[i] = expressions[i] is { } expression
                        ? await evaluator.EvaluateAsync(expression, input.Columns, row, cancellationToken)
                        : row[copied[i]];
                }
                yield return result;
            }
        }

        private static TableStream Project(ScanStage scan, TableStream data)
        {
            var columns = RequireColumns(scan);
            if (data.Columns.Except(scan.Table.Columns).Any() || columns.Except(data.Columns).Any())
                throw new InvalidOperationException($"The data of table '{scan.Table.Name}' does not match the declared columns");
            if (columns.SequenceEqual(data.Columns))
                return data;
            var ordinals = columns.Select(c => TableStream.GetOrdinal(data.Columns, c.Name)).ToArray();
            return new TableStream(columns, data.Rows.Select(row => (IReadOnlyList<object?>)ordinals.Select(i => row[i]).ToArray()));
        }

        private static TableStream AsTable(object? value) =>
            value as TableStream ?? throw new InvalidOperationException("Expected a table");

        private static IReadOnlyList<ColumnDefinition> RequireColumns(PlanStage stage) =>
            stage.Columns ?? throw new NotSupportedException("The columns of this stage are unknown");

        private static void CheckSchema(IReadOnlyList<ColumnDefinition> actual, IReadOnlyList<ColumnDefinition> expected, string source)
        {
            if (!actual.SequenceEqual(expected))
                throw new InvalidOperationException($"The data of {source} does not match the declared columns");
        }
    }
}
