namespace MyKusto
{
    public static class InMemoryExecutor
    {
        public static object? Execute(LanguageModel model, IReadOnlyList<PlanStage> stages, object? input, Func<TableDefinition, TableData>? tables = null)
        {
            var evaluator = new ExpressionEvaluator(model);
            var current = input;
            foreach (var stage in stages)
                current = ExecuteStage(evaluator, stage, current, tables);
            return current;
        }

        private static object? ExecuteStage(ExpressionEvaluator evaluator, PlanStage stage, object? input, Func<TableDefinition, TableData>? tables)
        {
            switch (stage)
            {
                case ScanStage scan:
                {
                    var source = tables ?? throw new InvalidOperationException($"No data for table '{scan.Table.Name}'");
                    var data = source(scan.Table);
                    CheckSchema(data, scan.Table.Columns, $"table '{scan.Table.Name}'");
                    return data;
                }
                case FilterStage filter:
                {
                    var table = AsTable(input);
                    var rows = table.Rows.Where(row => evaluator.Evaluate(filter.Condition, table, row) is true).ToList();
                    return new TableData(table.Columns, rows);
                }
                case ProjectStage project:
                {
                    var table = AsTable(input);
                    var rows = table.Rows
                        .Select(row => (IReadOnlyList<object?>)project.Projections.Select(c => evaluator.Evaluate(c.Expression, table, row)).ToArray())
                        .ToList();
                    return new TableData(RequireColumns(stage), rows);
                }
                case ExtendStage extend:
                {
                    var table = AsTable(input);
                    var columns = RequireColumns(stage);
                    var defined = extend.Projections.ToDictionary(c => c.Name, c => c.Expression);
                    var rows = table.Rows
                        .Select(row => (IReadOnlyList<object?>)columns
                            .Select(c => defined.TryGetValue(c.Name, out var expression) ? evaluator.Evaluate(expression, table, row) : row[table.GetOrdinal(c.Name)])
                            .ToArray())
                        .ToList();
                    return new TableData(columns, rows);
                }
                case FunctionStage function:
                {
                    var result = evaluator.EvaluateCall(function.Call, AsTable(input), null, null);
                    if (function.OutputType is TableDataType expected)
                    {
                        if (result is not TableData data)
                            throw new InvalidOperationException($"Function '{function.Function.Name}' must return a table");
                        CheckSchema(data, expected.Columns, $"function '{function.Function.Name}'");
                    }
                    return result;
                }
            }
            throw new InvalidOperationException($"Unknown stage '{stage.GetType().Name}'");
        }

        private static TableData AsTable(object? value) =>
            value as TableData ?? throw new InvalidOperationException("Expected a table");

        private static IReadOnlyList<ColumnDefinition> RequireColumns(PlanStage stage) =>
            stage.Columns ?? throw new NotSupportedException("The columns of this stage are unknown");

        private static void CheckSchema(TableData data, IReadOnlyList<ColumnDefinition> expected, string source)
        {
            if (!data.Columns.SequenceEqual(expected))
                throw new InvalidOperationException($"The data of {source} does not match the declared columns");
        }
    }
}
