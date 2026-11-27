namespace DVetter.NyraQL.Tests
{
    public class SqliteSplitTestRunner
    {
        public static IEnumerable<object[]> Cases() => DataDrivenTest.Cases("SqliteSplitTests");

        [Theory]
        [MemberData(nameof(Cases))]
        public void Splits(string name)
        {
            DataDrivenTest.Run("SqliteSplitTests", name, code =>
            {
                var query = new QueryEngine(TestModel.Model, TestModel.Mapping, dialect: SqlDialect.Sqlite).Prepare(code);
                Assert.Empty(query.Diagnostics);
                Assert.NotNull(query.Plan);
                Assert.NotNull(query.Sql);
                var parameters = (query.Sql.ParameterNames ?? []).Zip(query.Sql.Parameters, (n, p) => $"-- {n} = {ResultWriter.FormatValue(p)}");
                return PlanWriter.Write(query.Plan) + "\n\n" + string.Join("\n", [query.Sql.Sql, .. parameters]);
            });
        }
    }
}
