namespace MyKusto.Tests
{
    public class ExecutionTestRunner
    {
        public static IEnumerable<object[]> Cases() => DataDrivenTest.Cases("ExecutionTests");

        [Theory]
        [MemberData(nameof(Cases))]
        public void Executes(string name)
        {
            DataDrivenTest.Run("ExecutionTests", name, code =>
            {
                var query = new QueryEngine(TestModel.Model, TestModel.Mapping).Prepare(code);
                Assert.Empty(query.Diagnostics);
                Assert.NotNull(query.Plan);

                var original = InMemoryExecutor.Execute(TestModel.Model, QueryPlanner.Build(query.Context).Stages, null, TestModel.GetData);
                var split = InMemoryExecutor.Execute(TestModel.Model, query.Plan.Plan.Stages, null, TestModel.GetData);
                Assert.Equal(ResultWriter.Write(original), ResultWriter.Write(split));
                return ResultWriter.Write(split);
            });
        }
    }
}
