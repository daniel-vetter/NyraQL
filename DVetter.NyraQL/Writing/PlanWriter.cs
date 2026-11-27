namespace DVetter.NyraQL
{
    public static class PlanWriter
    {
        public static string Write(QueryPlan plan) => string.Join("\n", plan.Stages.Select(WriteStage));

        public static string Write(SplitPlan plan) =>
            string.Join("\n", plan.Plan.Stages.Select((stage, i) => (i < plan.SqlStageCount ? "[SQL]    " : "[Memory] ") + WriteStage(stage).Replace("\n", "\n         ")));

        public static string WriteStageText(PlanStage stage) => WriteStage(stage).Split('\n')[0];

        private static string WriteStage(PlanStage stage)
        {
            var text = stage switch
            {
                ScanStage scan => $"Scan {scan.Table.Name}",
                FilterStage filter => $"Filter {WriteExpression(filter.Condition)}",
                ProjectStage project => $"Project {WriteColumns(project.Projections)}",
                ExtendStage extend => $"Extend {WriteColumns(extend.Projections)}",
                FunctionStage function => $"Function {WriteExpression(function.Call)}",
                EvaluateStage evaluate => $"Evaluate {WriteExpression(evaluate.Expression)}",
                SortStage sort => $"Sort {string.Join(", ", sort.Keys.Select(k => WriteExpression(k.Expression) + (k.Descending ? " desc" : "")))}",
                TakeStage take => $"Take {take.Count}" + (take.Offset > 0 ? $" offset {take.Offset}" : ""),
                SummarizeStage summarize => $"Summarize {WriteColumns(summarize.Aggregations)}" + (summarize.Groups.Count == 0 ? "" : $" by {WriteColumns(summarize.Groups)}"),
                JoinStage join => $"Join {(join.IsLeft ? "left " : "")}({string.Join(" | ", join.Right.Stages.Select(WriteStageText))}) on {string.Join(", ", join.Keys.Select(k => $"{k.Left} == {k.Right}"))}",
                UnionStage union => $"Union ({string.Join(" | ", union.Right.Stages.Select(WriteStageText))})",
            };
            return $"{text}\n  -> {WriteOutput(stage)}";
        }

        private static string WriteOutput(PlanStage stage)
        {
            if (stage.Columns != null)
                return string.Join(", ", stage.Columns.Select(c => $"{c.Name}: {c.Type.Name}"));
            if (stage is FunctionStage { OutputType: { } type })
                return Types.GetDisplayName(type);
            return "(unknown)";
        }

        private static string WriteColumns(IReadOnlyList<PlanColumn> columns) =>
            string.Join(", ", columns.Select(c => $"{c.Name} = {WriteExpression(c.Expression)}"));

        private static string WriteExpression(SyntaxNode node) => CodeWriter.Write(node).Trim() is var code && CodeFormatter.Format(code) is { } formatted ? formatted : code;
    }
}
