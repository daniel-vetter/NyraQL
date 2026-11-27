namespace DVetter.NyraQL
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
            FunctionCallExpressionNode call when GetReturnType(context, call, null) is OpaqueType opaque => opaque,
            PipeExpressionNode pipe when Scopes.GetOutputType(context, pipe) is OpaqueType opaque => opaque,
            _ => GetType(context, expression),
        };

        public static IReadOnlyDictionary<string, IReadOnlyList<ColumnDefinition>> GetTableArguments(AnalysisContext context, FunctionCallExpressionNode call)
        {
            var result = new Dictionary<string, IReadOnlyList<ColumnDefinition>>();
            var function = context.Model.FindFunction(call.Name.Text);
            foreach (var (name, value) in FunctionArguments.Resolve(call, function))
            {
                if (function?.Parameters.FirstOrDefault(p => p.Name == name) is { Type: TableType } && Scopes.GetOutputColumns(context, value) is { } columns)
                    result.TryAdd(name, columns);
            }
            return result;
        }

        public static Func<NameReferenceNode, ScalarType> ColumnsOf(IReadOnlyList<ColumnDefinition>? columns) =>
            name => columns?.FirstOrDefault(c => c.Name == name.Identifier.Text)?.Type ?? DataType.Any;

        public static ScalarType Infer(LanguageModel model, Func<NameReferenceNode, ScalarType> column, ExpressionNode expression)
        {
            return expression switch
            {
                NumberLiteralExpressionNode number => number.Token.Text.Contains('.') ? DataType.Decimal : DataType.Long,
                StringLiteralExpressionNode => DataType.String,
                BoolLiteralExpressionNode or InExpressionNode => DataType.Bool,
                NullLiteralExpressionNode => DataType.Any,
                ParameterReferenceNode parameter => model.FindParameter(parameter.Name)?.Type ?? DataType.Any,
                TimeSpanLiteralExpressionNode => DataType.TimeSpan,
                DateTimeLiteralExpressionNode => DataType.DateTime,
                NegateExpressionNode negate => Infer(model, column, negate.Operand) is var operand && (IsNumeric(operand) || operand == DataType.TimeSpan) ? operand : DataType.Any,
                NameReferenceNode name => column(name),
                FunctionCallExpressionNode call => GetReturnType(model, column, call, null) is ScalarType scalar ? scalar : DataType.Any,
                ParenthesizedExpressionNode parenthesized => Infer(model, column, parenthesized.Expression),
                NotExpressionNode => DataType.Bool,
                BinaryExpressionNode binary => GetBinaryType(model, column, binary),
                PipeExpressionNode => DataType.Any,
                MissingExpressionNode => DataType.Any,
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
                if (function.Parameters.FirstOrDefault(p => p.Name == name) is not { Type: TableType })
                    argumentTypes.TryAdd(name, Infer(model, column, value));
            }
            return function.GetReturnType(new ReturnTypeContext(inputColumns, argumentTypes, tableArguments));
        }

        private static Func<NameReferenceNode, ScalarType> ColumnsInScope(AnalysisContext context) =>
            name => Scopes.GetColumnsInScope(context, name)?.FirstOrDefault(c => c.Name == name.Identifier.Text)?.Type
                ?? (Scopes.FindScalarLet(context, name) is { } let ? GetType(context, let.Expression) : DataType.Any);

        public static string GetDisplayName(DataType type) => type switch
        {
            ScalarType scalar => GetDisplayName(scalar),
            TableType => "table",
            OpaqueType opaque => opaque.Name,
        };

        private static ScalarType GetBinaryType(LanguageModel model, Func<NameReferenceNode, ScalarType> column, BinaryExpressionNode binary)
        {
            if (binary is EqualsExpressionNode or NotEqualsExpressionNode
                or CaseInsensitiveEqualsExpressionNode or CaseInsensitiveNotEqualsExpressionNode
                or LessThanExpressionNode or LessThanOrEqualExpressionNode
                or GreaterThanExpressionNode or GreaterThanOrEqualExpressionNode
                or ContainsExpressionNode or StartsWithExpressionNode or EndsWithExpressionNode or NotContainsExpressionNode or NotStartsWithExpressionNode or NotEndsWithExpressionNode
                or AndExpressionNode or OrExpressionNode)
                return DataType.Bool;

            var left = Infer(model, column, binary.Left);
            var right = Infer(model, column, binary.Right);
            if (left == DataType.Any || right == DataType.Any)
                return DataType.Any;

            return (binary, left, right) switch
            {
                (SubtractExpressionNode, DateTimeType, DateTimeType) => DataType.TimeSpan,
                (AddExpressionNode, StringType, StringType) => DataType.String,
                (AddExpressionNode or SubtractExpressionNode, DateTimeType, TimeSpanType) => DataType.DateTime,
                (AddExpressionNode or SubtractExpressionNode, TimeSpanType, TimeSpanType) => DataType.TimeSpan,
                _ when IsNumeric(left) && IsNumeric(right) => WidestNumeric(left, right),
                _ => DataType.Any,
            };
        }

        public static bool IsNumeric(ScalarType type) => type is LongType or DecimalType or RealType;

        public static ScalarType? Unify(ScalarType left, ScalarType right) => (left, right) switch
        {
            _ when left == right => left,
            (AnyType, _) => right,
            (_, AnyType) => left,
            _ when IsNumeric(left) && IsNumeric(right) => WidestNumeric(left, right),
            _ => null,
        };

        public static bool Accepts(ScalarType parameter, ScalarType argument) => parameter switch
        {
            _ when argument == DataType.Any || parameter == DataType.Any => true,
            DecimalType or RealType => IsNumeric(argument),
            _ => parameter == argument,
        };

        public static string GetDisplayName(ScalarType type) => type.Name;

        private static ScalarType WidestNumeric(ScalarType left, ScalarType right)
        {
            if (left == DataType.Real || right == DataType.Real)
                return DataType.Real;
            if (left == DataType.Decimal || right == DataType.Decimal)
                return DataType.Decimal;
            return DataType.Long;
        }
    }
}
