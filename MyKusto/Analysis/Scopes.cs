namespace MyKusto
{
    public static class Scopes
    {
        public static bool IsTablePosition(AnalysisContext context, ExpressionNode expression)
        {
            return context.Index.GetParent(expression) switch
            {
                DocumentNode => true,
                PipeExpressionNode pipe => pipe.Source == expression,
                ParenthesizedExpressionNode parenthesized => IsTablePosition(context, parenthesized),
                _ => false,
            };
        }

        public static IReadOnlyList<ColumnDefinition>? GetOutputColumns(AnalysisContext context, ExpressionNode tabular)
        {
            return tabular switch
            {
                NameReferenceNode name => context.Model.FindTable(name.Identifier.Text)?.Columns,
                ParenthesizedExpressionNode parenthesized => GetOutputColumns(context, parenthesized.Expression),
                PipeExpressionNode pipe => pipe.QueryOperator switch
                {
                    WhereOperatorNode => GetOutputColumns(context, pipe.Source),
                    ProjectOperatorNode project => GetProjectedColumns(context, project.Projections).ToList(),
                    ExtendOperatorNode extend => Extend(GetOutputColumns(context, pipe.Source), GetProjectedColumns(context, extend.Projections)),
                    _ => null,
                },
                _ => null,
            };
        }

        public static string? GetProjectionName(ProjectionNode projection)
        {
            return projection switch
            {
                NamedProjectionNode named when named.Name.Error == null => named.Name.Text,
                ExpressionProjectionNode { Expression: NameReferenceNode name } => name.Identifier.Text,
                _ => null,
            };
        }

        private static IEnumerable<ColumnDefinition> GetProjectedColumns(AnalysisContext context, ProjectionListNode projections)
        {
            foreach (var projection in projections.Projections)
            {
                var name = GetProjectionName(projection);
                if (name == null)
                    continue;

                var expression = projection switch
                {
                    NamedProjectionNode named => named.Expression,
                    ExpressionProjectionNode unnamed => unnamed.Expression,
                };
                yield return new ColumnDefinition(name, Types.GetType(context, expression));
            }
        }

        private static IReadOnlyList<ColumnDefinition>? Extend(IReadOnlyList<ColumnDefinition>? input, IEnumerable<ColumnDefinition> added)
        {
            if (input == null)
                return null;

            var result = input.ToList();
            foreach (var column in added)
            {
                var existing = result.FindIndex(c => c.Name == column.Name);
                if (existing >= 0)
                    result[existing] = column;
                else
                    result.Add(column);
            }
            return result;
        }

        public static IReadOnlyList<ColumnDefinition>? GetColumnsInScope(AnalysisContext context, SyntaxNode node)
        {
            foreach (var ancestor in context.Index.GetAncestors(node))
            {
                if (ancestor is QueryOperatorNode && context.Index.GetParent(ancestor) is PipeExpressionNode pipe)
                    return GetOutputColumns(context, pipe.Source);
            }

            return [];
        }
    }
}
