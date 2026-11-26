namespace MyKusto
{
    public static class ProjectionAnalyzer
    {
        public static IEnumerable<Diagnostic> Analyze(AnalysisContext context)
        {
            foreach (var projections in context.Index.GetAll<ProjectionListNode>())
            {
                var isExtend = context.Index.GetParent(projections) is ExtendOperatorNode;
                var seen = new HashSet<string>();

                foreach (var projection in projections.Projections)
                {
                    if (projection.Error != null)
                        continue;

                    if (isExtend && projection is ExpressionProjectionNode)
                    {
                        yield return new Diagnostic(projection, "Columns in 'extend' need a name: name = expression");
                        continue;
                    }

                    var name = Scopes.GetProjectionName(projection);
                    if (name == null)
                    {
                        if (projection is ExpressionProjectionNode)
                            yield return new Diagnostic(projection, "Computed columns need a name: name = expression");
                        continue;
                    }

                    if (!seen.Add(name))
                        yield return new Diagnostic(projection, $"Column '{name}' is defined more than once");
                }
            }
        }
    }
}
