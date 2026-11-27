namespace DVetter.NyraQL
{
    public static class FunctionCallAnalyzer
    {
        public static IEnumerable<Diagnostic> Analyze(AnalysisContext context)
        {
            foreach (var call in context.Index.GetAll<FunctionCallExpressionNode>())
            {
                if (call.Error != null || call.Name.Error != null)
                    continue;

                var function = context.Model.FindFunction(call.Name.Text);
                if (function == null)
                {
                    yield return new Diagnostic(call.Name, $"Unknown function '{call.Name.Text}'");
                    continue;
                }

                var given = new HashSet<string>();
                var hasBrokenArgument = false;
                foreach (var argument in call.Arguments.Arguments)
                {
                    if (argument.Error == null && !FunctionArguments.IsNamed(argument))
                    {
                        if (FunctionArguments.AllowsPositional(function, call.Arguments))
                        {
                            given.Add(function.Parameters[0].Name);
                            continue;
                        }
                        yield return new Diagnostic(argument.Value, "Argument name expected, e.g. name: value");
                        hasBrokenArgument = true;
                        continue;
                    }

                    if (argument.Error != null || argument.Name.Error != null)
                    {
                        hasBrokenArgument = true;
                        continue;
                    }

                    var name = argument.Name.Text;
                    if (function.Parameters.All(p => p.Name != name))
                        yield return new Diagnostic(argument.Name, $"Function '{function.Name}' has no parameter '{name}'");
                    else if (!given.Add(name))
                        yield return new Diagnostic(argument.Name, $"Parameter '{name}' is specified more than once");
                }

                if (hasBrokenArgument)
                    continue;

                foreach (var parameter in function.Parameters)
                {
                    if (parameter.IsRequired && !given.Contains(parameter.Name))
                        yield return new Diagnostic(call.Name, $"Missing argument '{parameter.Name}' for function '{function.Name}'");
                }
            }
        }
    }
}
