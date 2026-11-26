namespace MyKusto
{
    public static class Scopes
    {
        public static bool IsTablePosition(AnalysisContext context, ExpressionNode expression)
        {
            return context.Index.GetParent(expression) switch
            {
                DocumentNode => expression is not NameReferenceNode name || FindScalarLet(context, name) == null,
                ArgumentNode argument => IsTableArgument(context, argument),
                LetStatementNode => IsTabular(context, expression),
                PipeExpressionNode pipe => pipe.Source == expression,
                ParenthesizedExpressionNode parenthesized => IsTablePosition(context, parenthesized),
                JoinOperatorNode join => join.Right == expression,
                UnionOperatorNode union => union.Right == expression,
                _ => false,
            };
        }

        public static bool IsTableArgument(AnalysisContext context, ArgumentNode argument) =>
            GetParameter(context, argument)?.IsTable ?? false;

        public static ParameterDefinition? GetParameter(AnalysisContext context, ArgumentNode argument)
        {
            if (context.Index.GetParent(argument) is not ArgumentListNode list || context.Index.GetParent(list) is not FunctionCallExpressionNode call)
                return null;
            var function = context.Model.FindFunction(call.Name.Text);
            return FunctionArguments.GetParameterName(argument, list, function) is { } name ? function?.Parameters.FirstOrDefault(p => p.Name == name) : null;
        }

        public static IEnumerable<LetStatementNode> GetVisibleLets(AnalysisContext context, SyntaxNode node)
        {
            var lets = context.Document.Lets;
            var containing = node as LetStatementNode ?? context.Index.GetAncestors(node).OfType<LetStatementNode>().FirstOrDefault();
            var visible = containing == null ? lets.Count : lets.ToList().IndexOf(containing);
            return lets.Take(visible).Where(l => l.Name.Error == null).Reverse();
        }

        public static LetStatementNode? FindLet(AnalysisContext context, NameReferenceNode name) =>
            GetVisibleLets(context, name).FirstOrDefault(l => l.Name.Text == name.Identifier.Text);

        public static bool IsTabular(AnalysisContext context, ExpressionNode expression) => expression switch
        {
            PipeExpressionNode => true,
            ParenthesizedExpressionNode parenthesized => IsTabular(context, parenthesized.Expression),
            NameReferenceNode name => FindLet(context, name) is { } let ? IsTabular(context, let.Expression) : context.Model.FindTable(name.Identifier.Text) != null,
            FunctionCallExpressionNode call => context.Model.FindFunction(call.Name.Text) is { HasTableInput: false } && Types.GetReturnType(context, call, null) is TableDataType,
            _ => false,
        };

        public static LetStatementNode? FindScalarLet(AnalysisContext context, NameReferenceNode name) =>
            FindLet(context, name) is { } let && !IsTabular(context, let.Expression) ? let : null;

        public static ExpressionNode ResolveConstant(AnalysisContext context, ExpressionNode expression) => expression switch
        {
            ParenthesizedExpressionNode parenthesized => ResolveConstant(context, parenthesized.Expression),
            NameReferenceNode name when !IsColumn(context, name) && FindScalarLet(context, name) is { } let => ResolveConstant(context, let.Expression),
            _ => expression,
        };

        public static bool IsColumn(AnalysisContext context, NameReferenceNode name) =>
            GetColumnsInScope(context, name)?.Any(c => c.Name == name.Identifier.Text) ?? FindScalarLet(context, name) == null;

        public static HashSet<string> RemovedColumns(ProjectAwayOperatorNode away) =>
            away.Columns.Expressions.OfType<NameReferenceNode>().Select(n => n.Identifier.Text).ToHashSet();

        public static IReadOnlyList<(string NewName, string OldName)> Renames(ProjectRenameOperatorNode rename) =>
            rename.Renames.Projections
                .OfType<NamedProjectionNode>()
                .Where(p => p.Name.Error == null && p.Expression is NameReferenceNode)
                .Select(p => (p.Name.Text, ((NameReferenceNode)p.Expression).Identifier.Text))
                .ToList();

        public static IReadOnlyList<ColumnDefinition> Rename(IReadOnlyList<ColumnDefinition> input, IReadOnlyList<(string NewName, string OldName)> renames) =>
            input.Select(c => renames.FirstOrDefault(r => r.OldName == c.Name) is { NewName: { } newName } ? c with { Name = newName } : c).ToList();

        public static IReadOnlyList<ColumnDefinition> UnionColumns(IReadOnlyList<ColumnDefinition> left, IReadOnlyList<ColumnDefinition> right) =>
            [.. left, .. right.Where(r => left.All(l => l.Name != r.Name))];

        public static (IReadOnlyList<ColumnDefinition> Columns, IReadOnlyList<(string RightName, string OutputName)> RightNames) JoinColumns(
            IReadOnlyList<ColumnDefinition> left, IReadOnlyList<ColumnDefinition> right)
        {
            var columns = left.ToList();
            var names = new List<(string, string)>();
            foreach (var column in right)
            {
                var name = column.Name;
                for (var suffix = 1; columns.Any(c => c.Name == name); suffix++)
                    name = column.Name + suffix;
                columns.Add(column with { Name = name });
                names.Add((column.Name, name));
            }
            return (columns, names);
        }

        public static IReadOnlyList<ColumnDefinition>? GetOutputColumns(AnalysisContext context, ExpressionNode tabular) =>
            (GetOutputType(context, tabular) as TableDataType)?.Columns;

        public static DataType? GetOutputType(AnalysisContext context, ExpressionNode tabular)
        {
            return tabular switch
            {
                NameReferenceNode name when FindLet(context, name) is { } let => IsTabular(context, let.Expression) ? GetOutputType(context, let.Expression) : null,
                NameReferenceNode name => context.Model.FindTable(name.Identifier.Text) is { } table ? DataType.Table(table.Columns) : null,
                ParenthesizedExpressionNode parenthesized => GetOutputType(context, parenthesized.Expression),
                PipeExpressionNode pipe => GetPipeOutputType(context, pipe),
                FunctionCallExpressionNode call when context.Model.FindFunction(call.Name.Text) is { HasTableInput: false } => Types.GetReturnType(context, call, null),
                _ => null,
            };
        }

        private static DataType? GetPipeOutputType(AnalysisContext context, PipeExpressionNode pipe)
        {
            var input = GetOutputColumns(context, pipe.Source);
            return pipe.QueryOperator switch
            {
                WhereOperatorNode => input == null ? null : DataType.Table(input),
                ProjectOperatorNode project => DataType.Table(GetProjectedColumns(context, project.Projections).ToList()),
                ExtendOperatorNode extend => Extend(input, GetProjectedColumns(context, extend.Projections)) is { } columns ? DataType.Table(columns) : null,
                FunctionCallOperatorNode call => context.Model.FindFunction(call.Call.Name.Text) is { HasTableInput: true } ? Types.GetReturnType(context, call.Call, input) : null,
                SortOperatorNode or TakeOperatorNode or TopOperatorNode => input == null ? null : DataType.Table(input),
                SummarizeOperatorNode summarize => DataType.Table(GetSummarizeColumns(context, summarize).ToList()),
                DistinctOperatorNode distinct => DataType.Table(GetProjectedColumns(context, distinct.Columns).ToList()),
                CountOperatorNode => DataType.Table([new ColumnDefinition("count", ScalarType.Long)]),
                JoinOperatorNode join => input != null && GetOutputColumns(context, join.Right) is { } right ? DataType.Table(JoinColumns(input, right).Columns) : null,
                ProjectAwayOperatorNode away => input == null ? null : DataType.Table(input.Where(c => !RemovedColumns(away).Contains(c.Name)).ToList()),
                ProjectRenameOperatorNode rename => input == null ? null : DataType.Table(Rename(input, Renames(rename))),
                UnionOperatorNode union => input != null && GetOutputColumns(context, union.Right) is { } unioned ? DataType.Table(UnionColumns(input, unioned)) : null,
                MissingQueryOperatorNode => null,
            };
        }

        public static IEnumerable<ColumnDefinition> GetSummarizeColumns(AnalysisContext context, SummarizeOperatorNode summarize)
        {
            var groups = summarize.Groups == null ? [] : GetProjectedColumns(context, summarize.Groups);
            return groups.Concat(GetProjectedColumns(context, summarize.Aggregations, isAggregation: true));
        }

        public static bool IsAggregationList(AnalysisContext context, ProjectionListNode projections) =>
            context.Index.GetParent(projections) is SummarizeOperatorNode summarize && summarize.Aggregations == projections;

        public static string? GetProjectionName(ProjectionNode projection, bool isAggregation = false)
        {
            return projection switch
            {
                NamedProjectionNode named when named.Name.Error == null => named.Name.Text,
                ExpressionProjectionNode { Expression: NameReferenceNode name } => name.Identifier.Text,
                ExpressionProjectionNode { Expression: FunctionCallExpressionNode call } when isAggregation => GetAggregateName(call),
                _ => null,
            };
        }

        private static string? GetAggregateName(FunctionCallExpressionNode call) => call.Arguments.Arguments switch
        {
            [] => call.Name.Text,
            [{ Value: NameReferenceNode column }] => $"{call.Name.Text}_{column.Identifier.Text}",
            _ => null,
        };

        private static IEnumerable<ColumnDefinition> GetProjectedColumns(AnalysisContext context, ProjectionListNode projections, bool isAggregation = false) =>
            GetProjectedColumns(context, projections.Projections, isAggregation);

        private static IEnumerable<ColumnDefinition> GetProjectedColumns(AnalysisContext context, IEnumerable<ProjectionNode> projections, bool isAggregation = false)
        {
            foreach (var projection in projections)
            {
                var name = GetProjectionName(projection, isAggregation);
                if (name == null)
                    continue;

                yield return new ColumnDefinition(name, Types.GetType(context, GetProjectionExpression(projection)));
            }
        }

        public static ExpressionNode GetProjectionExpression(ProjectionNode projection) => projection switch
        {
            NamedProjectionNode named => named.Expression,
            ExpressionProjectionNode unnamed => unnamed.Expression,
        };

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
            ProjectionNode? projection = null;
            foreach (var ancestor in context.Index.GetAncestors(node))
            {
                if (ancestor is ProjectionNode current)
                    projection = current;
                if (ancestor is not QueryOperatorNode || context.Index.GetParent(ancestor) is not PipeExpressionNode pipe)
                    continue;

                var input = GetOutputColumns(context, pipe.Source);
                if (ancestor is not ExtendOperatorNode extend || projection == null)
                    return input;
                var earlier = extend.Projections.Projections.TakeWhile(p => p != projection).ToList();
                return Extend(input, GetProjectedColumns(context, earlier));
            }

            return [];
        }
    }
}
