namespace MyKusto
{
    public static class Types
    {
        public static ScalarType GetType(AnalysisContext context, ExpressionNode expression)
        {
            return expression switch
            {
                NumberLiteralExpressionNode number => number.Token.Text.Contains('.') ? ScalarType.Decimal : ScalarType.Long,
                StringLiteralExpressionNode => ScalarType.String,
                NameReferenceNode name => Scopes.GetColumnsInScope(context, name)?.FirstOrDefault(c => c.Name == name.Identifier.Text)?.Type ?? ScalarType.Unknown,
                FunctionCallExpressionNode call => GetReturnType(context, call, null) is ScalarDataType scalar ? scalar.Type : ScalarType.Unknown,
                ParenthesizedExpressionNode parenthesized => GetType(context, parenthesized.Expression),
                NotExpressionNode => ScalarType.Bool,
                BinaryExpressionNode binary => GetBinaryType(context, binary),
                PipeExpressionNode => ScalarType.Unknown,
                MissingExpressionNode => ScalarType.Unknown,
            };
        }

        public static DataType? GetReturnType(AnalysisContext context, FunctionCallExpressionNode call, IReadOnlyList<ColumnDefinition>? inputColumns)
        {
            var function = context.Model.FindFunction(call.Name.Text);
            if (function == null)
                return null;

            var argumentTypes = new Dictionary<string, ScalarType>();
            foreach (var argument in call.Arguments.Arguments)
            {
                if (argument.Error == null && argument.Name.Error == null)
                    argumentTypes.TryAdd(argument.Name.Text, GetType(context, argument.Value));
            }
            return function.GetReturnType(new ReturnTypeContext(inputColumns, argumentTypes));
        }

        public static string GetDisplayName(DataType type) => type switch
        {
            ScalarDataType scalar => scalar.Type.ToString().ToLowerInvariant(),
            TableDataType => "table",
            OpaqueDataType opaque => opaque.Name,
        };

        private static ScalarType GetBinaryType(AnalysisContext context, BinaryExpressionNode binary)
        {
            if (binary is EqualsExpressionNode or NotEqualsExpressionNode
                or CaseInsensitiveEqualsExpressionNode or CaseInsensitiveNotEqualsExpressionNode
                or LessThanExpressionNode or LessThanOrEqualExpressionNode
                or GreaterThanExpressionNode or GreaterThanOrEqualExpressionNode
                or ContainsExpressionNode or StartsWithExpressionNode or EndsWithExpressionNode
                or AndExpressionNode or OrExpressionNode)
                return ScalarType.Bool;

            var left = GetType(context, binary.Left);
            var right = GetType(context, binary.Right);
            if (left == ScalarType.Unknown || right == ScalarType.Unknown)
                return ScalarType.Unknown;

            return (binary, left, right) switch
            {
                (SubtractExpressionNode, ScalarType.DateTime, ScalarType.DateTime) => ScalarType.TimeSpan,
                (AddExpressionNode or SubtractExpressionNode, ScalarType.DateTime, ScalarType.TimeSpan) => ScalarType.DateTime,
                (AddExpressionNode or SubtractExpressionNode, ScalarType.TimeSpan, ScalarType.TimeSpan) => ScalarType.TimeSpan,
                _ when IsNumeric(left) && IsNumeric(right) => WidestNumeric(left, right),
                _ => ScalarType.Unknown,
            };
        }

        private static bool IsNumeric(ScalarType type) => type is ScalarType.Long or ScalarType.Decimal or ScalarType.Real;

        private static ScalarType WidestNumeric(ScalarType left, ScalarType right)
        {
            if (left == ScalarType.Real || right == ScalarType.Real)
                return ScalarType.Real;
            if (left == ScalarType.Decimal || right == ScalarType.Decimal)
                return ScalarType.Decimal;
            return ScalarType.Long;
        }
    }
}
