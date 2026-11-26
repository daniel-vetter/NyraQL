using System.Runtime.CompilerServices;

namespace MyKusto
{
    public static class InMemoryExecutor
    {
        public static async ValueTask<object?> ExecuteAsync(LanguageModel model, IReadOnlyList<PlanStage> stages, object? input, Func<TableDefinition, TableStream>? tables = null, CancellationToken cancellationToken = default)
        {
            var evaluator = new ExpressionEvaluator(model);
            var current = input;
            foreach (var stage in stages)
                current = await ExecuteStageAsync(evaluator, stage, current, tables, cancellationToken);
            return current;
        }

        private static async ValueTask<object?> ExecuteStageAsync(ExpressionEvaluator evaluator, PlanStage stage, object? input, Func<TableDefinition, TableStream>? tables, CancellationToken cancellationToken)
        {
            switch (stage)
            {
                case ScanStage scan:
                {
                    var source = tables ?? throw new InvalidOperationException($"No data for table '{scan.Table.Name}'");
                    var data = source(scan.Table);
                    CheckSchema(data.Columns, scan.Table.Columns, $"table '{scan.Table.Name}'");
                    return data;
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
                    var result = await evaluator.CallAsync(function.Call, AsTable(input), null, null, cancellationToken);
                    if (result is TableData data)
                        result = data.ToStream();
                    if (function.OutputType is TableDataType expected)
                    {
                        if (result is not TableStream stream)
                            throw new InvalidOperationException($"Function '{function.Function.Name}' must return a table");
                        CheckSchema(stream.Columns, expected.Columns, $"function '{function.Function.Name}'");
                    }
                    return result;
                }
            }
            throw new InvalidOperationException($"Unknown stage '{stage.GetType().Name}'");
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
