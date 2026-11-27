namespace DVetter.NyraQL
{
    public static class TypeAnalyzer
    {
        public static IEnumerable<Diagnostic> Analyze(AnalysisContext context)
        {
            foreach (var node in context.Index.GetAll<SyntaxNode>())
            {
                if (node.Error != null)
                    continue;

                var message = node switch
                {
                    BinaryExpressionNode binary => CheckBinary(context, binary),
                    NotExpressionNode not => Expect(context, not.Operand, DataType.Bool, "'not'"),
                    NegateExpressionNode negate => CheckNegate(context, negate),
                    InExpressionNode @in => CheckIn(context, @in),
                    WhereOperatorNode where => Expect(context, where.Condition, DataType.Bool, "'where'"),
                    FunctionCallExpressionNode call => CheckCall(context, call),
                    _ => null,
                };
                if (message != null)
                    yield return new Diagnostic(message.Value.Node, message.Value.Message);
            }
        }

        private static (SyntaxNode Node, string Message)? CheckBinary(AnalysisContext context, BinaryExpressionNode binary)
        {
            if (binary is LessThanExpressionNode or LessThanOrEqualExpressionNode or GreaterThanExpressionNode or GreaterThanOrEqualExpressionNode
                    or ContainsExpressionNode or StartsWithExpressionNode or EndsWithExpressionNode
                    or NotContainsExpressionNode or NotStartsWithExpressionNode or NotEndsWithExpressionNode
                && (binary.Left is NullLiteralExpressionNode || binary.Right is NullLiteralExpressionNode))
                return (binary.OperatorToken, $"'{binary.OperatorToken.Text}' with null is always null; use == null or != null");

            var left = Types.GetType(context, binary.Left);
            var right = Types.GetType(context, binary.Right);
            if (left == DataType.Any || right == DataType.Any)
                return null;

            var valid = binary switch
            {
                AndExpressionNode or OrExpressionNode => left == DataType.Bool && right == DataType.Bool,
                CaseInsensitiveEqualsExpressionNode or CaseInsensitiveNotEqualsExpressionNode or ContainsExpressionNode or StartsWithExpressionNode or EndsWithExpressionNode or NotContainsExpressionNode or NotStartsWithExpressionNode or NotEndsWithExpressionNode
                    => left == DataType.String && right == DataType.String,
                EqualsExpressionNode or NotEqualsExpressionNode or LessThanExpressionNode or LessThanOrEqualExpressionNode or GreaterThanExpressionNode or GreaterThanOrEqualExpressionNode
                    => Types.Unify(left, right) != null,
                AddExpressionNode or SubtractExpressionNode or MultiplyExpressionNode or DivideExpressionNode or ModuloExpressionNode
                    => Types.GetType(context, binary) != DataType.Any,
            };
            return valid
                ? null
                : (binary.OperatorToken, $"Operator '{binary.OperatorToken.Text}' cannot be applied to {Types.GetDisplayName(left)} and {Types.GetDisplayName(right)}");
        }

        private static (SyntaxNode Node, string Message)? CheckNegate(AnalysisContext context, NegateExpressionNode negate)
        {
            var type = Types.GetType(context, negate.Operand);
            return type == DataType.Any || Types.IsNumeric(type) || type == DataType.TimeSpan
                ? null
                : (negate.MinusToken, $"Operator '-' cannot be applied to {Types.GetDisplayName(type)}");
        }

        private static (SyntaxNode Node, string Message)? CheckIn(AnalysisContext context, InExpressionNode @in)
        {
            var left = Types.GetType(context, @in.Left);
            foreach (var value in @in.Values.Expressions)
            {
                if (value is PipeExpressionNode pipe)
                {
                    if (@in.Values.Expressions.Count > 1)
                        return (value, "A subquery must be the only value in 'in'");
                    if (Scopes.GetOutputColumns(context, pipe) is not { } columns)
                        continue;
                    if (columns.Count != 1)
                        return (value, $"A subquery in 'in' must return exactly one column, got {columns.Count}");
                    if (Types.Unify(left, columns[0].Type) == null)
                        return (value, $"Expected {Types.GetDisplayName(left)}, got {Types.GetDisplayName(columns[0].Type)}");
                    continue;
                }
                var type = Types.GetType(context, value);
                if (Types.Unify(left, type) == null)
                    return (value, $"Expected {Types.GetDisplayName(left)}, got {Types.GetDisplayName(type)}");
            }
            return null;
        }

        private static (SyntaxNode Node, string Message)? CheckCall(AnalysisContext context, FunctionCallExpressionNode call)
        {
            if (context.Model.FindFunction(call.Name.Text) is not { } function)
                return null;
            if (function == DateFunctions.FormatDateTime && DateFunctions.GetConstantFormat(call) is { } format && !DateTimeFormat.TryParse(format, out _, out var formatError))
                return (FunctionArguments.Resolve(call, function).First(a => a.Name == "format").Value, formatError);

            var argumentTypes = new Dictionary<string, ScalarType>();
            foreach (var (name, value) in FunctionArguments.Resolve(call, function))
            {
                var parameter = function.Parameters.FirstOrDefault(p => p.Name == name);
                if (parameter is { Type: TableType table })
                {
                    if (Unwrap(value) is not NameReferenceNode && !Scopes.IsTabular(context, value))
                        return (value, $"Parameter '{name}' of '{function.Name}' expects a table");
                    if (table.Columns != null && Scopes.GetOutputColumns(context, value) is { } actual && CheckSchema(table.Columns, actual) is { } problem)
                        return (value, $"Parameter '{name}' of '{function.Name}' {problem}");
                    continue;
                }
                var dataType = Types.GetDataType(context, value);
                if (parameter is { Type: OpaqueType expected })
                {
                    if (dataType is not OpaqueType actual || actual.Name != expected.Name)
                        return (value, $"Parameter '{name}' of '{function.Name}' expects {expected.Name}, got {DescribeArgument(context, value, dataType)}");
                    continue;
                }
                if (Unwrap(value) is PipeExpressionNode && dataType is not OpaqueType)
                    return (value, $"Parameter '{name}' of '{function.Name}' expects a value, not a table");
                if (dataType is OpaqueType opaque)
                    return (value, $"Parameter '{name}' of '{function.Name}' expects {(parameter?.Type is ScalarType scalar ? ExpectedName(scalar) : "a value")}, got {opaque.Name}");

                var type = Types.GetType(context, value);
                argumentTypes.TryAdd(name, type);
                if (parameter is { Type: ScalarType expectedType } && !Types.Accepts(expectedType, type))
                    return (value, $"Parameter '{name}' of '{function.Name}' expects {ExpectedName(expectedType)}, got {Types.GetDisplayName(type)}");
            }

            var input = function.HasTableInput && context.Index.GetParent(call) is FunctionCallOperatorNode @operator && context.Index.GetParent(@operator) is PipeExpressionNode pipe
                ? Scopes.GetOutputColumns(context, pipe.Source)
                : null;
            return function.Validate?.Invoke(new ReturnTypeContext(input, argumentTypes, Types.GetTableArguments(context, call))) is { } message ? (call.Name, message) : null;
        }

        private static string? CheckSchema(IReadOnlyList<ColumnDefinition> required, IReadOnlyList<ColumnDefinition> actual)
        {
            foreach (var column in required)
            {
                if (actual.FirstOrDefault(c => c.Name == column.Name) is not { } found)
                    return $"needs a column '{column.Name}' of type {Types.GetDisplayName(column.Type)}";
                if (Types.Unify(column.Type, found.Type) == null)
                    return $"needs column '{column.Name}' as {Types.GetDisplayName(column.Type)}, got {Types.GetDisplayName(found.Type)}";
            }
            return null;
        }

        private static string DescribeArgument(AnalysisContext context, ExpressionNode value, DataType type) =>
            Scopes.IsTabular(context, value) ? "a table" : Types.GetDisplayName(type);

        private static ExpressionNode Unwrap(ExpressionNode expression) => expression switch
        {
            ParenthesizedExpressionNode parenthesized => Unwrap(parenthesized.Expression),
            _ => expression,
        };

        private static string ExpectedName(ScalarType type) => type is DecimalType or RealType ? "a number" : Types.GetDisplayName(type);

        private static (SyntaxNode Node, string Message)? Expect(AnalysisContext context, ExpressionNode expression, ScalarType expected, string where)
        {
            if (expression.Error != null)
                return null;
            var type = Types.GetType(context, expression);
            return type == DataType.Any || type == expected
                ? null
                : (expression, $"{where} expects {Types.GetDisplayName(expected)}, got {Types.GetDisplayName(type)}");
        }
    }
}
