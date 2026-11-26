namespace MyKusto.Tests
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

                var original = await ExecuteAsync(QueryPlanner.Build(query.Context).Stages);
                var split = await ExecuteAsync(query.Plan.Plan.Stages);
                Assert.Equal(original, split);
                return split;
            });
        }

        private static async Task<string> ExecuteAsync(IReadOnlyList<PlanStage> stages)
        {
            var result = await InMemoryExecutor.ExecuteAsync(TestModel.Model, stages, null, TestModel.GetData, parameters: QueryParameters.Normalize(TestModel.Model, TestModel.ParameterValues));
            return ResultWriter.Write(await TableStream.MaterializeAsync(result));
        }
    }
}
