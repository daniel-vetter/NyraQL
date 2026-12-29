using System.Globalization;

namespace DVetter.NyraQL
{
    public static class QueryPlanner
    {
        public static QueryPlan Build(AnalysisContext context)
        {
            var subqueries = new Dictionary<ExpressionNode, QueryPlan>(ReferenceEqualityComparer.Instance);
            var plan = Build(context, context.Document.Expression, subqueries);
            foreach (var @in in context.Index.GetAll<InExpressionNode>())
            {
                if (GetSubquery(@in) is { } subquery)
                    subqueries[subquery] = Build(context, subquery, subqueries);
            }
            foreach (var argument in context.Index.GetAll<ArgumentNode>())
            {
                if (argument.Error == null && Scopes.IsTableArgument(context, argument))
                    subqueries[argument.Value] = Build(context, argument.Value, subqueries);
            }
            return plan;
        }

        public static PipeExpressionNode? GetSubquery(InExpressionNode @in) =>
            @in.Values.Expressions is [PipeExpressionNode pipe] ? pipe : null;

        private static QueryPlan Build(AnalysisContext context, ExpressionNode expression, IReadOnlyDictionary<ExpressionNode, QueryPlan> subqueries)
        {
            var stages = new List<PlanStage>();
            AddStages(context, expression, stages, subqueries);
            return new QueryPlan(context.Model, stages, subqueries);
        }

        private static void AddStages(AnalysisContext context, ExpressionNode expression, List<PlanStage> stages, IReadOnlyDictionary<ExpressionNode, QueryPlan> subqueries)
        {
            switch (expression)
            {
                case NameReferenceNode name when Scopes.FindLet(context, name) is { } let:
                    AddStages(context, let.Expression, stages, subqueries);
                    break;
                case NameReferenceNode name:
                    var table = context.Model.FindTable(name.Identifier.Text) ?? throw new NotSupportedException($"Unknown table '{name.Identifier.Text}'");
                    stages.Add(new ScanStage(table));
                    break;
                case ParenthesizedExpressionNode parenthesized:
                    AddStages(context, parenthesized.Expression, stages, subqueries);
                    break;
                case PipeExpressionNode pipe:
                    AddStages(context, pipe.Source, stages, subqueries);
                    if (stages[^1] is EvaluateStage)
                        throw new NotSupportedException("A value cannot be the input of '|'");
                    stages.AddRange(CreateStages(context, pipe, stages[^1].Columns, subqueries));
                    break;
                case FunctionCallExpressionNode call when context.Model.FindFunction(call.Name.Text) is { HasTableInput: false } function:
                    stages.Add(new FunctionStage(function, (FunctionCallExpressionNode)Resolve(context, call), Types.GetReturnType(context, call, null)));
                    break;
                default:
                    stages.Add(new EvaluateStage(Resolve(context, expression)));
                    break;
            }
        }

        private static IEnumerable<PlanStage> CreateStages(AnalysisContext context, PipeExpressionNode pipe, IReadOnlyList<ColumnDefinition>? input, IReadOnlyDictionary<ExpressionNode, QueryPlan> subqueries)
        {
            var columns = Scopes.GetOutputColumns(context, pipe);
            return pipe.QueryOperator switch
            {
                WhereOperatorNode where => [new FilterStage(Resolve(context, where.Condition), columns)],
                ProjectOperatorNode project => [new ProjectStage(GetColumns(context, project.Projections), columns)],
                ExtendOperatorNode extend => CreateExtendStages(context, GetColumns(context, extend.Projections), input, columns),
                FunctionCallOperatorNode call => [new FunctionStage(
                    context.Model.FindFunction(call.Call.Name.Text) ?? throw new NotSupportedException($"Unknown function '{call.Call.Name.Text}'"),
                    (FunctionCallExpressionNode)Resolve(context, call.Call),
                    Scopes.GetOutputType(context, pipe))],
                SortOperatorNode sort => [new SortStage(GetSortKeys(context, sort.Keys, descendingByDefault: false), columns)],
                TakeOperatorNode take => [new TakeStage(GetCount(context, take.Count, "take"), columns)],
                TopOperatorNode top => [new SortStage(GetSortKeys(context, top.Keys, descendingByDefault: true), columns), new TakeStage(GetCount(context, top.Count, "top"), columns)],
                SummarizeOperatorNode summarize => [new SummarizeStage(
                    summarize.Groups == null ? [] : GetColumns(context, summarize.Groups),
                    GetColumns(context, summarize.Aggregations, isAggregation: true),
                    columns)],
                DistinctOperatorNode distinct => [new SummarizeStage(GetColumns(context, distinct.Columns), [], columns)],
                CountOperatorNode => [new SummarizeStage([], [new PlanColumn("count", CountCall())], columns)],
                JoinOperatorNode join => [CreateJoin(context, join, input, columns, subqueries)],
                ProjectAwayOperatorNode or ProjectRenameOperatorNode => [new ProjectStage(CreateRenaming(pipe.QueryOperator, input, columns), columns)],
                UnionOperatorNode union => [new UnionStage(Build(context, union.Right, subqueries), input ?? throw new NotSupportedException("The columns before 'union' are unknown"), columns, union)],
                MissingQueryOperatorNode => throw new NotSupportedException("The query contains errors"),
            };
        }

        private static IEnumerable<PlanStage> CreateExtendStages(AnalysisContext context, IReadOnlyList<PlanColumn> projections, IReadOnlyList<ColumnDefinition>? input, IReadOnlyList<ColumnDefinition>? columns)
        {
            var groups = new List<List<PlanColumn>> { new() };
            foreach (var projection in projections)
            {
                var defined = groups[^1].Select(c => c.Name).ToHashSet();
                if (ColumnPruner.GetReferencedColumns(projection.Expression).Overlaps(defined))
                    groups.Add([]);
                groups[^1].Add(projection);
            }

            var current = input;
            for (var i = 0; i < groups.Count; i++)
            {
                IReadOnlyList<ColumnDefinition>? output;
                if (i == groups.Count - 1)
                    output = columns;
                else if (current == null)
                    output = null;
                else
                    output = Extend(current, groups[i].Select(c => new ColumnDefinition(c.Name, Types.GetType(context, c.Expression))));
                yield return new ExtendStage(groups[i], output);
                current = output;
            }
        }

        private static IReadOnlyList<ColumnDefinition> Extend(IReadOnlyList<ColumnDefinition> input, IEnumerable<ColumnDefinition> added)
        {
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

        private static IReadOnlyList<PlanColumn> CreateRenaming(QueryOperatorNode queryOperator, IReadOnlyList<ColumnDefinition>? input, IReadOnlyList<ColumnDefinition>? columns)
        {
            if (input == null || columns == null)
                throw new NotSupportedException("The columns before 'project-away' or 'project-rename' are unknown");
            var renames = queryOperator is ProjectRenameOperatorNode rename ? Scopes.Renames(rename) : [];
            return columns
                .Select(c => new PlanColumn(c.Name, ColumnReference(renames.FirstOrDefault(r => r.NewName == c.Name) is { OldName: { } old } ? old : c.Name)))
                .ToList();
        }

        private static NameReferenceNode ColumnReference(string name) => new(new TokenNode("", name));

        private static JoinStage CreateJoin(AnalysisContext context, JoinOperatorNode join, IReadOnlyList<ColumnDefinition>? input, IReadOnlyList<ColumnDefinition>? columns, IReadOnlyDictionary<ExpressionNode, QueryPlan> subqueries)
        {
            var right = Build(context, join.Right, subqueries);
            var rightColumns = right.Stages[^1].Columns ?? throw new NotSupportedException("The columns of the joined table are unknown");
            var left = input ?? throw new NotSupportedException("The columns before 'join' are unknown");
            var keys = join.Conditions.Conditions.Select(c => (c.Left.Text, c.RightColumn.Text)).ToList();
            return new JoinStage(join.IsLeftJoin, right, keys, Scopes.JoinColumns(left, rightColumns).RightNames, left, columns, join);
        }

        private static IReadOnlyList<SortKey> GetSortKeys(AnalysisContext context, SortKeyListNode keys, bool descendingByDefault) =>
            keys.Keys.Select(k => new SortKey(Resolve(context, k.Expression), k.Direction == null ? descendingByDefault : k.IsDescending, Types.GetType(context, k.Expression))).ToList();

        private static long GetCount(AnalysisContext context, ExpressionNode count, string keyword) =>
            Scopes.ResolveConstant(context, count) is NumberLiteralExpressionNode number ? long.Parse(number.Token.Text, CultureInfo.InvariantCulture) : throw new NotSupportedException($"'{keyword}' expects a whole number");

        private static FunctionCallExpressionNode CountCall() =>
            new(new TokenNode("", "count"), new TokenNode("", "("), new ArgumentListNode([], []), new TokenNode("", ")"));

        private static IReadOnlyList<PlanColumn> GetColumns(AnalysisContext context, ProjectionListNode projections, bool isAggregation = false) =>
            projections.Projections
                .Select(p => new PlanColumn(
                    Scopes.GetProjectionName(p, isAggregation) ?? throw new NotSupportedException("Computed columns need a name"),
                    Resolve(context, Scopes.GetProjectionExpression(p))))
                .ToList();

        private static ExpressionNode Resolve(AnalysisContext context, ExpressionNode expression) =>
            ExpressionRewriter.Replace(expression, node =>
                context.Index.GetParent(node) is ArgumentNode argument && Scopes.IsTableArgument(context, argument) ? node
                : node is NameReferenceNode name && !Scopes.IsColumn(context, name) && Scopes.FindScalarLet(context, name) is { } let
                    ? ExpressionRewriter.Wrap(Resolve(context, let.Expression))
                    : null);
    }
}
