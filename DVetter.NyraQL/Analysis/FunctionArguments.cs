namespace DVetter.NyraQL
{
    public static class FunctionArguments
    {
        public static bool IsNamed(ArgumentNode argument) => argument.Colon.Text == ":";

        public static bool AllowsPositional(FunctionDefinition? function, ArgumentListNode arguments) =>
            function is { Parameters.Count: 1 } && arguments.Arguments.Count == 1;

        public static string? GetParameterName(ArgumentNode argument, ArgumentListNode arguments, FunctionDefinition? function)
        {
            if (IsNamed(argument))
                return argument.Name.Text;
            return AllowsPositional(function, arguments) ? function!.Parameters[0].Name : null;
        }

        public static IEnumerable<(string Name, ExpressionNode Value)> Resolve(FunctionCallExpressionNode call, FunctionDefinition? function)
        {
            foreach (var argument in call.Arguments.Arguments)
            {
                if (argument.Error == null && GetParameterName(argument, call.Arguments, function) is { } name)
                    yield return (name, argument.Value);
            }
        }
    }
}
