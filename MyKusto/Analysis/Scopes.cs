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
                    _ => null,
                },
                _ => null,
            };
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
