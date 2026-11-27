namespace DVetter.NyraQL
{
    public sealed record SplitPlan(QueryPlan Plan, int SqlStageCount)
    {
        public IReadOnlyList<PlanStage> SqlStages => Plan.Stages.Take(SqlStageCount).ToList();
        public IReadOnlyList<PlanStage> InMemoryStages => Plan.Stages.Skip(SqlStageCount).ToList();
        public QueryPlan SqlPlan => Plan with { Stages = SqlStages };
    }
}
