namespace DVetter.NyraQL
{
    public static class ProjectionAnalyzer
    {
        public static IEnumerable<Diagnostic> Analyze(AnalysisContext context)
        {
            foreach (var projections in context.Index.GetAll<ProjectionListNode>())
            {
                switch (context.Index.GetParent(projections))
                {
                    case SummarizeOperatorNode summarize when summarize.Groups == projections:
                        continue;
                    case SummarizeOperatorNode summarize:
                    {
                        var seen = new HashSet<string>();
                        var groups = summarize.Groups == null ? [] : Check(summarize.Groups, seen, isExtend: false, isAggregation: false);
                        foreach (var diagnostic in groups.Concat(Check(projections, seen, isExtend: false, isAggregation: true)))
                            yield return diagnostic;
                        break;
                    }
                    case var parent:
                        foreach (var diagnostic in Check(projections, [], parent is ExtendOperatorNode, isAggregation: false))
                            yield return diagnostic;
                        break;
                }
            }
        }

        private static IEnumerable<Diagnostic> Check(ProjectionListNode projections, HashSet<string> seen, bool isExtend, bool isAggregation)
        {
            foreach (var projection in projections.Projections)
            {
                if (projection.Error != null)
                    continue;

                if (isExtend && projection is ExpressionProjectionNode)
                {
                    yield return new Diagnostic(projection, "Columns in 'extend' need a name: name = expression");
                    continue;
                }

                var name = Scopes.GetProjectionName(projection, isAggregation);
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
