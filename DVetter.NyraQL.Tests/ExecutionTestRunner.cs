namespace DVetter.NyraQL.Tests
{
    public class ExecutionTestRunner
    {
        public static IEnumerable<object[]> Cases() => DataDrivenTest.Cases("ExecutionTests");

        [Theory]
        [MemberData(nameof(Cases))]
        public async Task Executes(string name)
        {
            await DataDrivenTest.RunAsync("ExecutionTests", name, async code =>
            {
                var query = new QueryEngine(TestModel.Model, TestModel.Mapping).Prepare(code);
                Assert.Empty(query.Diagnostics);
                Assert.NotNull(query.Plan);

                var original = await ExecuteAsync(QueryPlanner.Build(query.Context));
                var split = await ExecuteAsync(query.Plan.Plan);
                Assert.Equal(original, split);
                return split;
            });
        }

        private static async Task<string> ExecuteAsync(QueryPlan plan)
        {
            var result = await InMemoryExecutor.ExecuteAsync(TestModel.Model, plan.Stages, null, TestModel.GetData, parameters: QueryParameters.Normalize(TestModel.Model, TestModel.ParameterValues), subqueries: plan.Subqueries);
            return ResultWriter.Write(await TableStream.MaterializeAsync(result));
        }
    }
}
