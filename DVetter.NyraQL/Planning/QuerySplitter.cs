namespace DVetter.NyraQL
{
    public sealed class QuerySplitter
    {
        private readonly LanguageModel _model;
        private readonly Func<FunctionDefinition, bool> _canTranslate;
        private readonly Func<ExpressionNode, bool> _canTranslateExpression;
        private readonly IReadOnlyDictionary<ExpressionNode, QueryPlan>? _subqueries;
        private readonly Func<TableDefinition, bool> _canScan;

        private QuerySplitter(QueryPlan plan, Func<FunctionDefinition, bool> canTranslate, Func<ExpressionNode, bool>? canTranslateExpression, Func<TableDefinition, bool>? canScan)
        {
            _canScan = canScan ?? (_ => true);
            _model = plan.Model;
            _subqueries = plan.Subqueries;
            _canTranslate = canTranslate;
            _canTranslateExpression = canTranslateExpression ?? (_ => true);
        }

        public static SplitPlan Split(QueryPlan plan, SqlDialect dialect, Func<TableDefinition, bool>? canScan = null) =>
            Split(plan, dialect.CanTranslate, dialect.CanTranslate, canScan);

        public static SplitPlan Split(QueryPlan plan, Func<FunctionDefinition, bool> canTranslate, Func<ExpressionNode, bool>? canTranslateExpression = null, Func<TableDefinition, bool>? canScan = null)
        {
            var splitter = new QuerySplitter(plan, canTranslate, canTranslateExpression, canScan);
            var stages = new List<PlanStage>();
            foreach (var stage in plan.Stages)
                stages.AddRange(splitter.Decompose(stage, stages.LastOrDefault()?.Columns, !stages.All(splitter.IsTranslatable)));

            splitter.MoveFiltersForward(stages);
            splitter.MoveTakesForward(stages);
            var pruned = ColumnPruner.Prune(stages);
            var sqlCount = pruned.TakeWhile(splitter.IsTranslatable).Count();
            return new SplitPlan(plan with { Stages = pruned }, sqlCount);
        }

        internal static IReadOnlyList<UnboundedRead> FindUnboundedReads(SplitPlan plan, Func<FunctionDefinition, bool> canTranslate, Func<ExpressionNode, bool>? canTranslateExpression = null, Func<TableDefinition, bool>? canScan = null)
        {
            var reads = new List<UnboundedRead>();
            Collect(plan, false, null);
            foreach (var subquery in plan.Plan.Subqueries?.Values ?? [])
                Collect(Split(subquery, canTranslate, canTranslateExpression, canScan), false, null);
            return reads;

            void Collect(SplitPlan split, bool consumed, SyntaxNode? consumer)
            {
                var splitter = new QuerySplitter(split.Plan, canTranslate, canTranslateExpression, canScan);
                var memory = split.InMemoryStages;
                if (split.SqlStages is [ScanStage scan, ..] sql
                    && !sql.Any(s => s is FilterStage or TakeStage or SummarizeStage)
                    && (consumed || memory.SkipWhile(s => s is ExtendStage or ProjectStage or UnionStage).FirstOrDefault() is not (null or TakeStage)))
                    reads.Add(new UnboundedRead(scan.Table, memory.Count == 0 ? consumer : splitter.FindCause(memory[0])));

                foreach (var stage in memory)
                {
                    if (stage is JoinStage join)
                        Collect(Split(join.Right, canTranslate, canTranslateExpression, canScan), true, join.Source);
                    else if (stage is UnionStage union)
                        Collect(Split(union.Right, canTranslate, canTranslateExpression, canScan), false, union.Source);
                }
            }
        }

        private SyntaxNode? FindCause(PlanStage stage) => stage switch
        {
            FilterStage filter => FindCause(filter.Condition),
            ProjectStage project => FindCause(project.Projections.Select(c => c.Expression)),
            ExtendStage extend => FindCause(extend.Projections.Select(c => c.Expression)),
            SortStage sort => FindCause(sort.Keys.Select(k => k.Expression)),
            SummarizeStage summarize => FindCause(summarize.Groups.Concat(summarize.Aggregations).Select(c => c.Expression)),
            FunctionStage function => function.Call,
            EvaluateStage evaluate => evaluate.Expression,
            JoinStage join => join.Right.Stages.Select(FindCause).FirstOrDefault(n => n != null) ?? join.Source,
            UnionStage union => union.Right.Stages.Select(FindCause).FirstOrDefault(n => n != null) ?? union.Source,
            ScanStage or TakeStage => null,
        };

        private SyntaxNode? FindCause(IEnumerable<ExpressionNode> expressions) =>
            expressions.Select(FindCause).FirstOrDefault(n => n != null);

        private SyntaxNode? FindCause(SyntaxNode node) =>
            IsTranslatable(node) ? null : node.GetChildren().Select(FindCause).FirstOrDefault(n => n != null) ?? node;

        private void MoveTakesForward(List<PlanStage> stages)
        {
            for (var i = 1; i < stages.Count; i++)
            {
                var sqlCount = stages.TakeWhile(IsTranslatable).Count();
                if (i <= sqlCount || stages[i] is not TakeStage take)
                    continue;

                var position = i;
                while (position > sqlCount && stages[position - 1] is ExtendStage or ProjectStage)
                {
                    stages[position] = stages[position - 1];
                    position--;
                }

                if (position != i)
                    stages[position] = new TakeStage(take.Count, stages[position - 1].Columns, take.Offset);
            }
        }

        public bool IsTranslatable(PlanStage stage) => stage switch
        {
            ScanStage scan => _canScan(scan.Table),
            FilterStage filter => IsTranslatable(filter.Condition),
            ProjectStage project => project.Projections.All(c => IsTranslatable(c.Expression)),
            ExtendStage extend => extend.Projections.All(c => IsTranslatable(c.Expression)),
            SortStage sort => sort.Keys.All(k => IsTranslatable(k.Expression)),
            TakeStage => true,
            SummarizeStage summarize => summarize.Groups.Concat(summarize.Aggregations).All(c => IsTranslatable(c.Expression)),
            JoinStage join => join.Right.Stages.All(IsTranslatable),
            UnionStage union => union.Right.Stages.All(IsTranslatable),
            FunctionStage or EvaluateStage => false,
        };

        private bool IsTranslatable(SyntaxNode node) => node switch
        {
            PipeExpressionNode pipe => _subqueries != null && _subqueries.TryGetValue(pipe, out var subquery) && subquery.Stages.All(IsTranslatable),
            ExpressionNode expression when !_canTranslateExpression(expression) => false,
            FunctionCallExpressionNode call when _model.FindFunction(call.Name.Text) is not { } function || !_canTranslate(function) => false,
            _ => node.GetChildren().All(IsTranslatable),
        };

        private IEnumerable<PlanStage> Decompose(PlanStage stage, IReadOnlyList<ColumnDefinition>? input, bool afterMemoryStage)
        {
            if (IsTranslatable(stage) && !(afterMemoryStage && stage is FilterStage))
                return [stage];

            return stage switch
            {
                FilterStage filter => GetConjuncts(filter.Condition).Select(c => new FilterStage(c, filter.Columns)),
                ExtendStage extend => SplitExtend(extend, input),
                _ => [stage],
            };
        }

        private static IEnumerable<ExpressionNode> GetConjuncts(ExpressionNode condition) => condition switch
        {
            ParenthesizedExpressionNode parenthesized => GetConjuncts(parenthesized.Expression),
            AndExpressionNode and => GetConjuncts(and.Left).Concat(GetConjuncts(and.Right)),
            _ => [condition],
        };

        private IEnumerable<PlanStage> SplitExtend(ExtendStage extend, IReadOnlyList<ColumnDefinition>? input)
        {
            var translatable = extend.Projections.Where(c => IsTranslatable(c.Expression)).ToList();
            var remaining = extend.Projections.Where(c => !IsTranslatable(c.Expression)).ToList();
            if (input == null || extend.Columns == null || translatable.Count == 0)
                return [extend];

            var definedFirst = translatable.Select(c => c.Name).ToHashSet();
            if (remaining.Any(c => ColumnPruner.GetReferencedColumns(c.Expression).Overlaps(definedFirst)))
                return [extend];

            var middle = Extend(input, translatable.Select(c => extend.Columns.First(o => o.Name == c.Name)));
            var final = Extend(middle, remaining.Select(c => extend.Columns.First(o => o.Name == c.Name)));
            if (!final.SequenceEqual(extend.Columns))
                return [extend];

            return [new ExtendStage(translatable, middle), new ExtendStage(remaining, extend.Columns)];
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

        private void MoveFiltersForward(List<PlanStage> stages)
        {
            for (var i = 1; i < stages.Count; i++)
            {
                var sqlCount = stages.TakeWhile(IsTranslatable).Count();
                if (i <= sqlCount || stages[i] is not FilterStage filter || !IsTranslatable(filter))
                    continue;

                var position = i;
                var condition = filter.Condition;
                while (position > sqlCount && TryMoveBefore(condition, stages[position - 1], out var moved))
                {
                    stages[position] = stages[position - 1];
                    condition = moved;
                    position--;
                }

                if (position != i)
                    stages[position] = new FilterStage(condition, stages[position - 1].Columns);
            }
        }

        private bool TryMoveBefore(ExpressionNode condition, PlanStage before, out ExpressionNode moved)
        {
            moved = condition;
            var referenced = ColumnPruner.GetReferencedColumns(condition);
            IReadOnlyList<PlanColumn> definitions;
            switch (before)
            {
                case FilterStage or SortStage:
                    return true;
                case JoinStage join:
                    return referenced.All(name => join.LeftColumns.Any(c => c.Name == name));
                case SummarizeStage summarize:
                    if (!referenced.All(name => summarize.Groups.Any(c => c.Name == name)))
                        return false;
                    definitions = summarize.Groups.Where(c => referenced.Contains(c.Name)).ToList();
                    break;
                case ExtendStage extend:
                    definitions = extend.Projections.Where(c => referenced.Contains(c.Name)).ToList();
                    break;
                case ProjectStage project:
                    if (!referenced.All(name => project.Projections.Any(c => c.Name == name)))
                        return false;
                    definitions = project.Projections.Where(c => referenced.Contains(c.Name)).ToList();
                    break;
                default:
                    return false;
            }

            if (!definitions.All(c => IsTranslatable(c.Expression)))
                return false;

            var replacements = definitions
                .Where(c => c.Expression is not NameReferenceNode reference || reference.Identifier.Text != c.Name)
                .ToDictionary(c => c.Name, c => c.Expression);
            moved = replacements.Count == 0 ? condition : ExpressionRewriter.ReplaceColumns(condition, replacements);
            return true;
        }
    }
}
