namespace DVetter.NyraQL
{
    public static class ColumnPruner
    {
        public static IReadOnlyList<PlanStage> Prune(IReadOnlyList<PlanStage> stages, IReadOnlySet<string>? liveAtEnd = null)
        {
            var live = new IReadOnlySet<string>?[stages.Count];
            IReadOnlySet<string>? needed = liveAtEnd;
            for (var i = stages.Count - 1; i >= 0; i--)
            {
                live[i] = needed;
                needed = NeededInput(stages[i], needed);
            }

            var result = new List<PlanStage>();
            IReadOnlyList<ColumnDefinition>? input = null;
            for (var i = 0; i < stages.Count; i++)
            {
                var stage = Rebuild(stages[i], input, live[i]);
                result.Add(stage);
                input = stage.Columns;
            }
            return result;
        }

        public static HashSet<string> GetReferencedColumns(SyntaxNode node)
        {
            var result = new HashSet<string>();
            Collect(node);
            return result;

            void Collect(SyntaxNode current)
            {
                if (current is NameReferenceNode reference)
                    result.Add(reference.Identifier.Text);
                if (current is PipeExpressionNode)
                    return;
                foreach (var child in current.GetChildren())
                    Collect(child);
            }
        }

        private static IReadOnlySet<string>? NeededInput(PlanStage stage, IReadOnlySet<string>? output)
        {
            return stage switch
            {
                ScanStage => null,
                FilterStage filter => Union(output, filter.Condition),
                SortStage sort => Union(output, sort.Keys.Select(k => k.Expression).ToArray()),
                TakeStage => output,
                ProjectStage project => References(project.Projections.Select(c => c.Expression)),
                ExtendStage extend => output == null
                    ? null
                    : output.Except(extend.Projections.Select(c => c.Name)).Concat(References(extend.Projections.Select(c => c.Expression))).ToHashSet(),
                SummarizeStage summarize => References(summarize.Groups.Concat(summarize.Aggregations).Select(c => c.Expression)),
                JoinStage join => output == null
                    ? null
                    : output.Where(name => join.LeftColumns.Any(c => c.Name == name)).Concat(join.Keys.Select(k => k.Left)).ToHashSet(),
                FunctionStage or UnionStage or EvaluateStage => null,
            };
        }

        private static PlanStage Rebuild(PlanStage stage, IReadOnlyList<ColumnDefinition>? input, IReadOnlySet<string>? live)
        {
            switch (stage)
            {
                case ScanStage scan when live != null:
                {
                    var columns = scan.Table.Columns.Where(c => live.Contains(c.Name)).ToList();
                    return new ScanStage(scan.Table, columns.Count == 0 ? [scan.Table.Columns[0]] : columns);
                }
                case FilterStage filter:
                    return new FilterStage(filter.Condition, input);
                case SortStage sort:
                    return new SortStage(sort.Keys, input);
                case TakeStage take:
                    return new TakeStage(take.Count, input, take.Offset);
                case ExtendStage extend when input != null && extend.Columns != null:
                {
                    var columns = input.ToList();
                    foreach (var defined in extend.Projections)
                    {
                        var column = extend.Columns.First(c => c.Name == defined.Name);
                        var existing = columns.FindIndex(c => c.Name == column.Name);
                        if (existing >= 0)
                            columns[existing] = column;
                        else
                            columns.Add(column);
                    }
                    return new ExtendStage(extend.Projections, columns);
                }
                case JoinStage join when input != null && join.Columns != null:
                {
                    var rightNames = join.RightColumns.Where(c => live == null || live.Contains(c.OutputName)).ToList();
                    var rightLive = rightNames.Select(c => c.RightName).Concat(join.Keys.Select(k => k.Right)).ToHashSet();
                    var right = join.Right with { Stages = Prune(join.Right.Stages, rightLive) };
                    var columns = input.Concat(rightNames.Select(c => join.Columns.First(o => o.Name == c.OutputName))).ToList();
                    return new JoinStage(join.IsLeft, right, join.Keys, rightNames, input, columns, join.Source);
                }
                default:
                    return stage;
            }
        }

        private static IReadOnlySet<string>? Union(IReadOnlySet<string>? output, params ExpressionNode[] expressions) =>
            output == null ? null : output.Concat(References(expressions)).ToHashSet();

        private static HashSet<string> References(IEnumerable<ExpressionNode> expressions) =>
            expressions.SelectMany(GetReferencedColumns).ToHashSet();
    }
}
