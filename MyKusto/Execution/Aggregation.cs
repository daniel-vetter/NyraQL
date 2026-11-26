using System.Runtime.CompilerServices;

namespace MyKusto
{
    public static class Aggregation
    {
        public static async IAsyncEnumerable<IReadOnlyList<object?>> SummarizeAsync(ExpressionEvaluator evaluator, SummarizeStage summarize, TableStream input, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var calls = new List<FunctionCallExpressionNode>();
            var aggregations = summarize.Aggregations
                .Select(c => ExpressionRewriter.Replace(c.Expression, node =>
                {
                    if (node is not FunctionCallExpressionNode call || evaluator.Model.FindFunction(call.Name.Text) is not { IsAggregate: true })
                        return null;
                    calls.Add(call);
                    return new NameReferenceNode(new TokenNode("", $"__aggregate{calls.Count - 1}"));
                }))
                .ToList();
            var aggregateColumns = calls.Select((_, i) => new ColumnDefinition($"__aggregate{i}", ScalarType.Unknown)).ToList();

            var groups = new List<(object?[] Key, List<IReadOnlyList<object?>> Rows)>();
            var index = new Dictionary<object?[], int>(KeyComparer.Instance);
            await foreach (var row in input.Rows.WithCancellation(cancellationToken))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var key = new object?[summarize.Groups.Count];
                for (var i = 0; i < key.Length; i++)
                    key[i] = await evaluator.EvaluateAsync(summarize.Groups[i].Expression, input.Columns, row, cancellationToken);

                if (!index.TryGetValue(key, out var position))
                {
                    position = groups.Count;
                    index[key] = position;
                    groups.Add((key, []));
                }
                groups[position].Rows.Add(row);
            }

            if (groups.Count == 0 && summarize.Groups.Count == 0)
                groups.Add(([], []));

            foreach (var (key, rows) in groups)
            {
                var values = new object?[calls.Count];
                for (var i = 0; i < calls.Count; i++)
                    values[i] = await ComputeAsync(evaluator, calls[i], input.Columns, rows, cancellationToken);

                var result = new object?[key.Length + aggregations.Count];
                key.CopyTo(result, 0);
                for (var i = 0; i < aggregations.Count; i++)
                    result[key.Length + i] = await evaluator.EvaluateAsync(aggregations[i], aggregateColumns, values, cancellationToken);
                yield return result;
            }
        }

        private static async ValueTask<object?> ComputeAsync(ExpressionEvaluator evaluator, FunctionCallExpressionNode call, IReadOnlyList<ColumnDefinition> columns, List<IReadOnlyList<object?>> rows, CancellationToken cancellationToken)
        {
            var function = evaluator.Model.FindFunction(call.Name.Text)!;
            if (function == BuiltinFunctions.Count)
                return (long)rows.Count;

            var argument = FunctionArguments.Resolve(call, function).Select(a => a.Value).FirstOrDefault()
                ?? throw new InvalidOperationException($"Aggregate '{function.Name}' needs a value");
            var values = new List<object>();
            foreach (var row in rows)
            {
                if (await evaluator.EvaluateAsync(argument, columns, row, cancellationToken) is { } value)
                    values.Add(value);
            }

            if (function == BuiltinFunctions.DistinctCount)
                return (long)values.Distinct().Count();
            if (values.Count == 0)
                return null;
            if (function == BuiltinFunctions.Min)
                return values.Aggregate((a, b) => ExpressionEvaluator.CompareValues(a, b) <= 0 ? a : b);
            if (function == BuiltinFunctions.Max)
                return values.Aggregate((a, b) => ExpressionEvaluator.CompareValues(a, b) >= 0 ? a : b);
            if (function == BuiltinFunctions.Sum)
                return Sum(values);
            if (function == BuiltinFunctions.Avg)
                return values[0] is double ? values.Sum(v => (double)v) / values.Count : values.Sum(ToDecimal) / values.Count;
            throw new NotSupportedException($"Aggregate '{function.Name}' is not supported in memory");
        }

        private static object Sum(List<object> values) => values[0] switch
        {
            long => values.Aggregate(0L, (sum, v) => checked(sum + (long)v)),
            double => values.Sum(v => (double)v),
            _ => values.Sum(ToDecimal),
        };

        private static decimal ToDecimal(object value) => value switch
        {
            long l => l,
            decimal d => d,
            double d => (decimal)d,
            _ => throw new InvalidOperationException($"Expected a number, got '{value}'"),
        };

        private sealed class KeyComparer : IEqualityComparer<object?[]>
        {
            public static readonly KeyComparer Instance = new();

            public bool Equals(object?[]? x, object?[]? y) => x != null && y != null && x.SequenceEqual(y);

            public int GetHashCode(object?[] key)
            {
                var hash = new HashCode();
                foreach (var value in key)
                    hash.Add(value);
                return hash.ToHashCode();
            }
        }
    }
}
