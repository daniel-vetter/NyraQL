namespace DVetter.NyraQL
{
    public static class NameAnalyzer
    {
        public static IEnumerable<Diagnostic> Analyze(AnalysisContext context)
        {
            var defined = new HashSet<string>();
            foreach (var let in context.Document.Lets)
            {
                if (let.Name.Error != null)
                    continue;
                if (context.Model.FindTable(let.Name.Text) != null)
                    yield return new Diagnostic(let.Name, $"'{let.Name.Text}' is already a table");
                else if (!defined.Add(let.Name.Text))
                    yield return new Diagnostic(let.Name, $"'{let.Name.Text}' is already defined");
            }

            foreach (var reference in context.Index.GetAll<NameReferenceNode>())
            {
                var name = reference.Identifier.Text;
                var let = Scopes.FindLet(context, reference);

                if (Scopes.IsTablePosition(context, reference))
                {
                    if (let != null && !Scopes.IsTabular(context, let.Expression))
                        yield return new Diagnostic(reference, $"'{name}' is a value, not a table");
                    else if (let == null && context.Model.FindTable(name) == null)
                        yield return new Diagnostic(reference, $"Unknown table '{name}'");
                    continue;
                }

                var columns = Scopes.GetColumnsInScope(context, reference);
                if (columns == null || columns.Any(c => c.Name == name))
                    continue;

                if (let == null && context.Index.GetAncestors(reference).Any(a => a is QueryOperatorNode))
                    yield return new Diagnostic(reference, $"Unknown column '{name}'");
                else if (let == null)
                    yield return new Diagnostic(reference, $"Unknown name '{name}'");
                else if (Scopes.IsTabular(context, let.Expression))
                    yield return new Diagnostic(reference, $"'{name}' is a table and cannot be used as a value");
            }

            foreach (var parameter in context.Index.GetAll<ParameterReferenceNode>())
            {
                if (parameter.Token.Error == null && context.Model.FindParameter(parameter.Name) == null)
                    yield return new Diagnostic(parameter, $"Unknown parameter '@{parameter.Name}'");
            }
        }
    }
}
