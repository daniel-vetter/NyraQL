namespace MyKusto.Tests
{
    public class SplitTestRunner
    {
        public static IEnumerable<object[]> Cases() => DataDrivenTest.Cases("SplitTests");

        [Theory]
        [MemberData(nameof(Cases))]
        public void Splits(string name)
        {
            DataDrivenTest.Run("SplitTests", name, code =>
            {
                var query = new QueryEngine(TestModel.Model, TestModel.Mapping).Prepare(code);
                Assert.Empty(query.Diagnostics);
                Assert.NotNull(query.Plan);
                Assert.NotNull(query.Sql);
                return PlanWriter.Write(query.Plan) + "\n\n" + query.Sql.Sql;
            });
        }
    }
}
