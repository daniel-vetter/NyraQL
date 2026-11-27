namespace DVetter.NyraQL
{
    public static class JoinAnalyzer
    {
        public static IEnumerable<Diagnostic> Analyze(AnalysisContext context)
        {
            foreach (var join in context.Index.GetAll<JoinOperatorNode>())
            {
                if (context.Index.GetParent(join) is not PipeExpressionNode pipe)
                    continue;

                var left = Scopes.GetOutputColumns(context, pipe.Source);
                var right = Scopes.GetOutputColumns(context, join.Right);
                foreach (var condition in join.Conditions.Conditions)
                {
                    if (condition.Error != null || condition.Left.Error != null || condition.RightColumn.Error != null)
                        continue;

                    var leftColumn = left?.FirstOrDefault(c => c.Name == condition.Left.Text);
                    var rightColumn = right?.FirstOrDefault(c => c.Name == condition.RightColumn.Text);
                    if (left != null && leftColumn == null)
                        yield return new Diagnostic(condition.Left, $"Unknown column '{condition.Left.Text}' on the left side of the join");
                    if (right != null && rightColumn == null)
                        yield return new Diagnostic(condition.RightColumn, $"Unknown column '{condition.RightColumn.Text}' in the joined table");
                    if (leftColumn != null && rightColumn != null && Types.Unify(leftColumn.Type, rightColumn.Type) == null)
                        yield return new Diagnostic(condition, $"Cannot join {Types.GetDisplayName(leftColumn.Type)} with {Types.GetDisplayName(rightColumn.Type)}");
                }
            }
        }
    }
}
