namespace MyKusto
{
    public static class NameAnalyzer
    {
        public static IEnumerable<Diagnostic> Analyze(AnalysisContext context)
        {
            foreach (var reference in context.Index.GetAll<NameReferenceNode>())
            {
                var name = reference.Identifier.Text;

                if (Scopes.IsTablePosition(context, reference))
                {
                    if (context.Model.FindTable(name) == null)
                        yield return new Diagnostic(reference, $"Unknown table '{name}'");
                    continue;
                }

                var columns = Scopes.GetColumnsInScope(context, reference);
                if (columns == null)
                    continue;

                if (columns.All(c => c.Name != name))
                    yield return new Diagnostic(reference, $"Unknown column '{name}'");
            }

            foreach (var parameter in context.Index.GetAll<ParameterReferenceNode>())
            {
                if (parameter.Token.Error == null && context.Model.FindParameter(parameter.Name) == null)
                    yield return new Diagnostic(parameter, $"Unknown parameter '@{parameter.Name}'");
            }
        }
    }
}
