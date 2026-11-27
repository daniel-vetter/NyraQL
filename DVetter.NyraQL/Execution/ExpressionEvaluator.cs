namespace DVetter.NyraQL
{
    public sealed class ExpressionEvaluator(LanguageModel model, IReadOnlyDictionary<string, object?>? parameters = null, IReadOnlyDictionary<ExpressionNode, TableData>? tables = null)
    {
        private readonly Dictionary<ExpressionNode, SubqueryValues> _subqueryValues = new(ReferenceEqualityComparer.Instance);

        public LanguageModel Model => model;
        public IReadOnlyDictionary<string, object?> Parameters { get; } = parameters ?? new Dictionary<string, object?>();

        public async ValueTask<object?> EvaluateAsync(ExpressionNode expression, IReadOnlyList<ColumnDefinition>? columns, IReadOnlyList<object?>? row, CancellationToken cancellationToken)
        {
            return expression switch
            {
                NumberLiteralExpressionNode number => Literals.ParseNumber(number.Token.Text),
                StringLiteralExpressionNode text => Literals.Unescape(text.Token.Text),
                BoolLiteralExpressionNode flag => flag.Value,
                NullLiteralExpressionNode => null,
                ParameterReferenceNode parameter => QueryParameters.GetValue(Parameters, parameter.Name),
                InExpressionNode @in => await EvaluateInAsync(@in, columns, row, cancellationToken),
                TimeSpanLiteralExpressionNode timeSpan => Literals.ParseTimeSpan(timeSpan.Token.Text),
                DateTimeLiteralExpressionNode dateTime => Literals.ParseDateTime(dateTime.Value.Text) ?? throw new InvalidOperationException("Invalid date"),
                NegateExpressionNode negate => Negate(await EvaluateAsync(negate.Operand, columns, row, cancellationToken)),
                NameReferenceNode name => columns != null && row != null
                    ? row[TableStream.GetOrdinal(columns, name.Identifier.Text)]
                    : throw new InvalidOperationException($"Column '{name.Identifier.Text}' cannot be used here"),
                ParenthesizedExpressionNode parenthesized => await EvaluateAsync(parenthesized.Expression, columns, row, cancellationToken),
                NotExpressionNode not => await EvaluateAsync(not.Operand, columns, row, cancellationToken) is bool value ? !value : null,
                FunctionCallExpressionNode call => await CallAsync(call, null, columns, row, cancellationToken),
                AndExpressionNode and => await EvaluateAndAsync(and, columns, row, cancellationToken),
                OrExpressionNode or => await EvaluateOrAsync(or, columns, row, cancellationToken),
                BinaryExpressionNode binary => EvaluateBinary(binary,
                    await EvaluateAsync(binary.Left, columns, row, cancellationToken),
                    await EvaluateAsync(binary.Right, columns, row, cancellationToken)),
                PipeExpressionNode => throw new NotSupportedException("Subqueries are only allowed in 'in'"),
                MissingExpressionNode => throw new InvalidOperationException("The query contains errors"),
            };
        }

        public async ValueTask<object?> CallAsync(FunctionCallExpressionNode call, TableStream? input, IReadOnlyList<ColumnDefinition>? columns, IReadOnlyList<object?>? row, CancellationToken cancellationToken)
        {
            var function = model.FindFunction(call.Name.Text) ?? throw new InvalidOperationException($"Unknown function '{call.Name.Text}'");
            var implementation = function.Implementation ?? throw new NotSupportedException($"Function '{function.Name}' has no implementation");
            var arguments = new Dictionary<string, object?>();
            foreach (var (name, value) in FunctionArguments.Resolve(call, function))
            {
                arguments[name] = function.Parameters.FirstOrDefault(p => p.Name == name) is { Type: TableType }
                    ? GetTable(value)
                    : await EvaluateAsync(value, columns, row, cancellationToken);
            }
            cancellationToken.ThrowIfCancellationRequested();
            return await implementation(new FunctionInvocation(input, arguments, cancellationToken));
        }

        private TableData GetTable(ExpressionNode expression) =>
            tables != null && tables.TryGetValue(expression, out var table) ? table : throw new InvalidOperationException("The table argument was not loaded");

        private SubqueryValues GetSubqueryValues(ExpressionNode subquery)
        {
            if (_subqueryValues.TryGetValue(subquery, out var cached))
                return cached;
            var table = GetTable(subquery);
            if (table.Columns.Count != 1)
                throw new InvalidOperationException("A subquery in 'in' must return exactly one column");
            var values = new SubqueryValues();
            foreach (var row in table.Rows)
                values.Add(row[0]);
            return _subqueryValues[subquery] = values;
        }

        private static object? Negate(object? value) => value switch
        {
            null => null,
            long number => number == long.MinValue ? throw new QueryRuntimeException("Value out of range") : -number,
            decimal number => -number,
            double number => -number,
            TimeSpan span => -span,
            _ => throw new QueryRuntimeException($"Expected a number or timespan, got '{value}'"),
        };

        private async ValueTask<object?> EvaluateInAsync(InExpressionNode @in, IReadOnlyList<ColumnDefinition>? columns, IReadOnlyList<object?>? row, CancellationToken cancellationToken)
        {
            var left = await EvaluateAsync(@in.Left, columns, row, cancellationToken);
            if (QueryPlanner.GetSubquery(@in) is { } subquery)
            {
                var values = GetSubqueryValues(subquery);
                return (left == null ? values.SawNull : values.Contains(left)) != @in.IsNegated;
            }

            foreach (var expression in @in.Values.Expressions)
            {
                if (AreEqual(left, await EvaluateAsync(expression, columns, row, cancellationToken), caseInsensitive: false))
                    return !@in.IsNegated;
            }
            return @in.IsNegated;
        }

        private async ValueTask<object?> EvaluateAndAsync(AndExpressionNode and, IReadOnlyList<ColumnDefinition>? columns, IReadOnlyList<object?>? row, CancellationToken cancellationToken)
        {
            var left = AsBool(await EvaluateAsync(and.Left, columns, row, cancellationToken));
            if (left == false)
                return false;

            var right = AsBool(await EvaluateAsync(and.Right, columns, row, cancellationToken));
            if (right == false)
                return false;
            return left == null || right == null ? null : true;
        }

        private async ValueTask<object?> EvaluateOrAsync(OrExpressionNode or, IReadOnlyList<ColumnDefinition>? columns, IReadOnlyList<object?>? row, CancellationToken cancellationToken)
        {
            var left = AsBool(await EvaluateAsync(or.Left, columns, row, cancellationToken));
            if (left == true)
                return true;

            var right = AsBool(await EvaluateAsync(or.Right, columns, row, cancellationToken));
            if (right == true)
                return true;
            return left == null || right == null ? null : false;
        }

        private static bool? AsBool(object? value) => value switch
        {
            null => null,
            bool flag => flag,
            _ => throw new QueryRuntimeException($"Expected a bool, got '{value}'"),
        };

        private static object? EvaluateBinary(BinaryExpressionNode binary, object? left, object? right)
        {
            switch (binary)
            {
                case EqualsExpressionNode:
                    return AreEqual(left, right, caseInsensitive: false);
                case NotEqualsExpressionNode:
                    return !AreEqual(left, right, caseInsensitive: false);
                case CaseInsensitiveEqualsExpressionNode:
                    return AreEqual(left, right, caseInsensitive: true);
                case CaseInsensitiveNotEqualsExpressionNode:
                    return !AreEqual(left, right, caseInsensitive: true);
            }

            if (left == null || right == null)
                return null;

            try
            {
                return EvaluateNonNullBinary(binary, left, right);
            }
            catch (OverflowException e)
            {
                throw new QueryRuntimeException("Value out of range", e);
            }
            catch (ArgumentOutOfRangeException e)
            {
                throw new QueryRuntimeException("Date or time out of range", e);
            }
        }

        private static object EvaluateNonNullBinary(BinaryExpressionNode binary, object left, object right)
        {
            return binary switch
            {
                AddExpressionNode => Add(left, right),
                SubtractExpressionNode => Subtract(left, right),
                MultiplyExpressionNode => Arithmetic(left, right, (a, b) => checked(a * b), (a, b) => a * b, (a, b) => a * b),
                DivideExpressionNode => Arithmetic(left, right, (a, b) => a / NonZero(b), (a, b) => a / NonZero(b), (a, b) => a / NonZero(b)),
                ModuloExpressionNode => Arithmetic(left, right, (a, b) => a % NonZero(b), (a, b) => a % NonZero(b), (a, b) => a % NonZero(b)),
                LessThanExpressionNode => Compare(left, right) < 0,
                LessThanOrEqualExpressionNode => Compare(left, right) <= 0,
                GreaterThanExpressionNode => Compare(left, right) > 0,
                GreaterThanOrEqualExpressionNode => Compare(left, right) >= 0,
                ContainsExpressionNode => Lower(left).Contains(Lower(right), StringComparison.Ordinal),
                StartsWithExpressionNode => Lower(left).StartsWith(Lower(right), StringComparison.Ordinal),
                EndsWithExpressionNode => Lower(left).EndsWith(Lower(right), StringComparison.Ordinal),
                NotContainsExpressionNode => !Lower(left).Contains(Lower(right), StringComparison.Ordinal),
                NotStartsWithExpressionNode => !Lower(left).StartsWith(Lower(right), StringComparison.Ordinal),
                NotEndsWithExpressionNode => !Lower(left).EndsWith(Lower(right), StringComparison.Ordinal),
                AndExpressionNode or OrExpressionNode => throw new InvalidOperationException("Logical operators are evaluated separately"),
                EqualsExpressionNode or NotEqualsExpressionNode or CaseInsensitiveEqualsExpressionNode or CaseInsensitiveNotEqualsExpressionNode
                    => throw new InvalidOperationException("Equality is evaluated separately"),
            };
        }

        private static bool AreEqual(object? left, object? right, bool caseInsensitive) => (left, right) switch
        {
            (null, null) => true,
            (null, _) or (_, null) => false,
            _ when caseInsensitive => Lower(left) == Lower(right),
            _ => Compare(left, right) == 0,
        };

        private static object Add(object left, object right) => (left, right) switch
        {
            (string a, string b) => a + b,
            (DateTime a, TimeSpan b) => a + b,
            (TimeSpan a, TimeSpan b) => a + b,
            _ => Arithmetic(left, right, (a, b) => checked(a + b), (a, b) => a + b, (a, b) => a + b),
        };

        private static object Subtract(object left, object right) => (left, right) switch
        {
            (DateTime a, DateTime b) => a - b,
            (DateTime a, TimeSpan b) => a - b,
            (TimeSpan a, TimeSpan b) => a - b,
            _ => Arithmetic(left, right, (a, b) => checked(a - b), (a, b) => a - b, (a, b) => a - b),
        };

        private static object Arithmetic(object left, object right, Func<long, long, long> longs, Func<decimal, decimal, decimal> decimals, Func<double, double, double> doubles)
        {
            return (left, right) switch
            {
                (long a, long b) => longs(a, b),
                (double, _) or (_, double) => doubles(ToDouble(left), ToDouble(right)),
                _ => decimals(ToDecimal(left), ToDecimal(right)),
            };
        }

        public static int CompareValues(object left, object right) => Compare(left, right);

        private static int Compare(object left, object right)
        {
            return (left, right) switch
            {
                (string a, string b) => string.CompareOrdinal(a, b),
                (bool a, bool b) => a.CompareTo(b),
                (DateTime a, DateTime b) => a.CompareTo(b),
                (TimeSpan a, TimeSpan b) => a.CompareTo(b),
                (long a, long b) => a.CompareTo(b),
                (double, _) or (_, double) => ToDouble(left).CompareTo(ToDouble(right)),
                _ => ToDecimal(left).CompareTo(ToDecimal(right)),
            };
        }

        private static T NonZero<T>(T value) where T : System.Numerics.INumber<T> =>
            T.IsZero(value) ? throw new QueryRuntimeException("division by zero") : value;

        private static string Lower(object value) => value is string text
            ? text.ToLowerInvariant()
            : throw new QueryRuntimeException($"Expected a string, got '{value}'");

        private static double ToDouble(object value) => value switch
        {
            long l => l,
            decimal d => (double)d,
            double d => d,
            _ => throw new QueryRuntimeException($"Expected a number, got '{value}'"),
        };

        private static decimal ToDecimal(object value) => value switch
        {
            long l => l,
            decimal d => d,
            double d => (decimal)d,
            _ => throw new QueryRuntimeException($"Expected a number, got '{value}'"),
        };
    }
}
