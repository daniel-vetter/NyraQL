namespace DVetter.NyraQL
{
    public static class ReshapeAnalyzer
    {
        public static IEnumerable<Diagnostic> Analyze(AnalysisContext context)
        {
            foreach (var rename in context.Index.GetAll<ProjectRenameOperatorNode>())
            {
                var input = context.Index.GetParent(rename) is PipeExpressionNode pipe ? Scopes.GetOutputColumns(context, pipe.Source) : null;
                var renamed = Scopes.Renames(rename);
                foreach (var projection in rename.Renames.Projections)
                {
                    if (projection.Error != null)
                        continue;
                    if (projection is not NamedProjectionNode { Expression: NameReferenceNode } named)
                    {
                        yield return new Diagnostic(projection, "project-rename expects new = old");
                        continue;
                    }
                    var clash = input?.Any(c => c.Name == named.Name.Text && renamed.All(r => r.OldName != c.Name)) ?? false;
                    if (clash)
                        yield return new Diagnostic(named.Name, $"Column '{named.Name.Text}' already exists");
                }
            }

            foreach (var union in context.Index.GetAll<UnionOperatorNode>())
            {
                if (context.Index.GetParent(union) is not PipeExpressionNode pipe)
                    continue;
                var left = Scopes.GetOutputColumns(context, pipe.Source);
                var right = Scopes.GetOutputColumns(context, union.Right);
                if (left == null || right == null)
                    continue;
                foreach (var column in right)
                {
                    if (left.FirstOrDefault(c => c.Name == column.Name) is { } existing && Types.Unify(existing.Type, column.Type) == null)
                        yield return new Diagnostic(union.Right, $"Column '{column.Name}' is {Types.GetDisplayName(existing.Type)} on the left but {Types.GetDisplayName(column.Type)} in the union");
                }
            }
        }
    }
}
