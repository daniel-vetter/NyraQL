namespace MyKusto
{
    public sealed class ExpressionEvaluator(LanguageModel model)
    {
        public object? Evaluate(ExpressionNode expression, TableData? table, IReadOnlyList<object?>? row)
        {
            return expression switch
            {
                NumberLiteralExpressionNode number => Literals.ParseNumber(number.Token.Text),
                StringLiteralExpressionNode text => Literals.Unescape(text.Token.Text),
                NameReferenceNode name => table != null && row != null
                    ? row[table.GetOrdinal(name.Identifier.Text)]
                    : throw new InvalidOperationException($"Column '{name.Identifier.Text}' cannot be used here"),
                ParenthesizedExpressionNode parenthesized => Evaluate(parenthesized.Expression, table, row),
                NotExpressionNode not => Evaluate(not.Operand, table, row) is bool value ? !value : null,
                FunctionCallExpressionNode call => EvaluateCall(call, null, table, row),
                AndExpressionNode and => EvaluateAnd(and, table, row),
                OrExpressionNode or => EvaluateOr(or, table, row),
                BinaryExpressionNode binary => EvaluateBinary(binary, Evaluate(binary.Left, table, row), Evaluate(binary.Right, table, row)),
                PipeExpressionNode => throw new NotSupportedException("Subqueries are not supported yet"),
                MissingExpressionNode => throw new InvalidOperationException("The query contains errors"),
            };
        }

        public object? EvaluateCall(FunctionCallExpressionNode call, TableData? input, TableData? table, IReadOnlyList<object?>? row)
        {
            var function = model.FindFunction(call.Name.Text) ?? throw new InvalidOperationException($"Unknown function '{call.Name.Text}'");
            var implementation = function.Implementation ?? throw new NotSupportedException($"Function '{function.Name}' has no implementation");
            var arguments = call.Arguments.Arguments.ToDictionary(a => a.Name.Text, a => Evaluate(a.Value, table, row));
            return implementation(new FunctionInvocation(input, arguments));
        }

        private object? EvaluateAnd(AndExpressionNode and, TableData? table, IReadOnlyList<object?>? row)
        {
            var left = (bool?)Evaluate(and.Left, table, row);
            if (left == false)
                return false;

            var right = (bool?)Evaluate(and.Right, table, row);
            if (right == false)
                return false;
            return left == null || right == null ? null : true;
        }

        private object? EvaluateOr(OrExpressionNode or, TableData? table, IReadOnlyList<object?>? row)
        {
            var left = (bool?)Evaluate(or.Left, table, row);
            if (left == true)
                return true;

            var right = (bool?)Evaluate(or.Right, table, row);
            if (right == true)
                return true;
            return left == null || right == null ? null : false;
        }

        private static object? EvaluateBinary(BinaryExpressionNode binary, object? left, object? right)
        {
            if (left == null || right == null)
                return null;

            return binary switch
            {
                AddExpressionNode => Add(left, right),
                SubtractExpressionNode => Subtract(left, right),
                MultiplyExpressionNode => Arithmetic(left, right, (a, b) => checked(a * b), (a, b) => a * b, (a, b) => a * b),
                DivideExpressionNode => Arithmetic(left, right, (a, b) => a / NonZero(b), (a, b) => a / NonZero(b), (a, b) => a / NonZero(b)),
                ModuloExpressionNode => Arithmetic(left, right, (a, b) => a % NonZero(b), (a, b) => a % NonZero(b), (a, b) => a % NonZero(b)),
                EqualsExpressionNode => Compare(left, right) == 0,
                NotEqualsExpressionNode => Compare(left, right) != 0,
                LessThanExpressionNode => Compare(left, right) < 0,
                LessThanOrEqualExpressionNode => Compare(left, right) <= 0,
                GreaterThanExpressionNode => Compare(left, right) > 0,
                GreaterThanOrEqualExpressionNode => Compare(left, right) >= 0,
                CaseInsensitiveEqualsExpressionNode => Lower(left) == Lower(right),
                CaseInsensitiveNotEqualsExpressionNode => Lower(left) != Lower(right),
                ContainsExpressionNode => Lower(left).Contains(Lower(right), StringComparison.Ordinal),
                StartsWithExpressionNode => Lower(left).StartsWith(Lower(right), StringComparison.Ordinal),
                EndsWithExpressionNode => Lower(left).EndsWith(Lower(right), StringComparison.Ordinal),
                AndExpressionNode or OrExpressionNode => throw new InvalidOperationException("Logical operators are evaluated separately"),
            };
        }

        private static object Add(object left, object right) => (left, right) switch
        {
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
            T.IsZero(value) ? throw new DivideByZeroException("division by zero") : value;

        private static string Lower(object value) => value is string text
            ? text.ToLowerInvariant()
            : throw new InvalidOperationException($"Expected a string, got '{value}'");

        private static double ToDouble(object value) => value switch
        {
            long l => l,
            decimal d => (double)d,
            double d => d,
            _ => throw new InvalidOperationException($"Expected a number, got '{value}'"),
        };

        private static decimal ToDecimal(object value) => value switch
        {
            long l => l,
            decimal d => d,
            double d => (decimal)d,
            _ => throw new InvalidOperationException($"Expected a number, got '{value}'"),
        };
    }
}
