namespace MyKusto
{
    public static class Types
    {
        public static ScalarType GetType(AnalysisContext context, ExpressionNode expression) =>
            Infer(context.Model, ColumnsInScope(context), expression);

        public static DataType? GetReturnType(AnalysisContext context, FunctionCallExpressionNode call, IReadOnlyList<ColumnDefinition>? inputColumns) =>
            GetReturnType(context.Model, ColumnsInScope(context), call, inputColumns, GetTableArguments(context, call));

        public static DataType GetDataType(AnalysisContext context, ExpressionNode expression) => expression switch
        {
            ParenthesizedExpressionNode parenthesized => GetDataType(context, parenthesized.Expression),
            NameReferenceNode name when !Scopes.IsColumn(context, name) && Scopes.FindScalarLet(context, name) is { } let => GetDataType(context, let.Expression),
            FunctionCallExpressionNode call when GetReturnType(context, call, null) is OpaqueDataType opaque => opaque,
            PipeExpressionNode pipe when Scopes.GetOutputType(context, pipe) is OpaqueDataType opaque => opaque,
            _ => new ScalarDataType(GetType(context, expression)),
        };

        public static IReadOnlyDictionary<string, IReadOnlyList<ColumnDefinition>> GetTableArguments(AnalysisContext context, FunctionCallExpressionNode call)
        {
            var result = new Dictionary<string, IReadOnlyList<ColumnDefinition>>();
            var function = context.Model.FindFunction(call.Name.Text);
            foreach (var (name, value) in FunctionArguments.Resolve(call, function))
            {
                if (function?.Parameters.FirstOrDefault(p => p.Name == name) is { IsTable: true } && Scopes.GetOutputColumns(context, value) is { } columns)
                    result.TryAdd(name, columns);
            }
            return result;
        }

        public static Func<NameReferenceNode, ScalarType> ColumnsOf(IReadOnlyList<ColumnDefinition>? columns) =>
            name => columns?.FirstOrDefault(c => c.Name == name.Identifier.Text)?.Type ?? ScalarType.Unknown;

        public static ScalarType Infer(LanguageModel model, Func<NameReferenceNode, ScalarType> column, ExpressionNode expression)
        {
            return expression switch
            {
                NumberLiteralExpressionNode number => number.Token.Text.Contains('.') ? ScalarType.Decimal : ScalarType.Long,
                StringLiteralExpressionNode => ScalarType.String,
                BoolLiteralExpressionNode or InExpressionNode => ScalarType.Bool,
                NullLiteralExpressionNode => ScalarType.Unknown,
                ParameterReferenceNode parameter => model.FindParameter(parameter.Name)?.Type ?? ScalarType.Unknown,
                TimeSpanLiteralExpressionNode => ScalarType.TimeSpan,
                DateTimeLiteralExpressionNode => ScalarType.DateTime,
                NegateExpressionNode negate => Infer(model, column, negate.Operand) is var operand && (IsNumeric(operand) || operand == ScalarType.TimeSpan) ? operand : ScalarType.Unknown,
                NameReferenceNode name => column(name),
                FunctionCallExpressionNode call => GetReturnType(model, column, call, null) is ScalarDataType scalar ? scalar.Type : ScalarType.Unknown,
                ParenthesizedExpressionNode parenthesized => Infer(model, column, parenthesized.Expression),
                NotExpressionNode => ScalarType.Bool,
                BinaryExpressionNode binary => GetBinaryType(model, column, binary),
                PipeExpressionNode => ScalarType.Unknown,
                MissingExpressionNode => ScalarType.Unknown,
            };
        }

        public static DataType? GetReturnType(LanguageModel model, Func<NameReferenceNode, ScalarType> column, FunctionCallExpressionNode call, IReadOnlyList<ColumnDefinition>? inputColumns, IReadOnlyDictionary<string, IReadOnlyList<ColumnDefinition>>? tableArguments = null)
        {
            var function = model.FindFunction(call.Name.Text);
            if (function == null)
                return null;

            var argumentTypes = new Dictionary<string, ScalarType>();
            foreach (var (name, value) in FunctionArguments.Resolve(call, function))
            {
                if (function.Parameters.FirstOrDefault(p => p.Name == name) is not { IsTable: true })
                    argumentTypes.TryAdd(name, Infer(model, column, value));
            }
            return function.GetReturnType(new ReturnTypeContext(inputColumns, argumentTypes, tableArguments));
        }

        private static Func<NameReferenceNode, ScalarType> ColumnsInScope(AnalysisContext context) =>
            name => Scopes.GetColumnsInScope(context, name)?.FirstOrDefault(c => c.Name == name.Identifier.Text)?.Type
                ?? (Scopes.FindScalarLet(context, name) is { } let ? GetType(context, let.Expression) : ScalarType.Unknown);

        public static string GetDisplayName(DataType type) => type switch
        {
            ScalarDataType scalar => scalar.Type.ToString().ToLowerInvariant(),
            TableDataType => "table",
            OpaqueDataType opaque => opaque.Name,
        };

        private static ScalarType GetBinaryType(LanguageModel model, Func<NameReferenceNode, ScalarType> column, BinaryExpressionNode binary)
        {
            if (binary is EqualsExpressionNode or NotEqualsExpressionNode
                or CaseInsensitiveEqualsExpressionNode or CaseInsensitiveNotEqualsExpressionNode
                or LessThanExpressionNode or LessThanOrEqualExpressionNode
                or GreaterThanExpressionNode or GreaterThanOrEqualExpressionNode
                or ContainsExpressionNode or StartsWithExpressionNode or EndsWithExpressionNode or NotContainsExpressionNode or NotStartsWithExpressionNode or NotEndsWithExpressionNode
                or AndExpressionNode or OrExpressionNode)
                return ScalarType.Bool;

            var left = Infer(model, column, binary.Left);
            var right = Infer(model, column, binary.Right);
            if (left == ScalarType.Unknown || right == ScalarType.Unknown)
                return ScalarType.Unknown;

            return (binary, left, right) switch
            {
                (SubtractExpressionNode, ScalarType.DateTime, ScalarType.DateTime) => ScalarType.TimeSpan,
                (AddExpressionNode, ScalarType.String, ScalarType.String) => ScalarType.String,
                (AddExpressionNode or SubtractExpressionNode, ScalarType.DateTime, ScalarType.TimeSpan) => ScalarType.DateTime,
                (AddExpressionNode or SubtractExpressionNode, ScalarType.TimeSpan, ScalarType.TimeSpan) => ScalarType.TimeSpan,
                _ when IsNumeric(left) && IsNumeric(right) => WidestNumeric(left, right),
                _ => ScalarType.Unknown,
            };
        }

        public static bool IsNumeric(ScalarType type) => type is ScalarType.Long or ScalarType.Decimal or ScalarType.Real;

        public static ScalarType? Unify(ScalarType left, ScalarType right) => (left, right) switch
        {
            _ when left == right => left,
            (ScalarType.Unknown, _) => right,
            (_, ScalarType.Unknown) => left,
            _ when IsNumeric(left) && IsNumeric(right) => WidestNumeric(left, right),
            _ => null,
        };

        public static bool Accepts(ScalarType parameter, ScalarType argument) => parameter switch
        {
            _ when argument == ScalarType.Unknown || parameter == ScalarType.Unknown => true,
            ScalarType.Decimal or ScalarType.Real => IsNumeric(argument),
            _ => parameter == argument,
        };

        public static string GetDisplayName(ScalarType type) => type == ScalarType.Unknown ? "any" : type.ToString().ToLowerInvariant();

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
