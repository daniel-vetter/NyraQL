namespace DVetter.NyraQL.Tests
{
    public class PlanTestRunner
    {
        public static IEnumerable<object[]> Cases() => DataDrivenTest.Cases("PlanTests");

        [Theory]
        [MemberData(nameof(Cases))]
        public void Plans(string name)
        {
            DataDrivenTest.Run("PlanTests", name, code =>
            {
                var document = Parser.Parse(code);
                var context = new AnalysisContext(document, SyntaxIndex.Build(document), TestModel.Model);
                Assert.Empty(SemanticAnalyzer.Analyze(context));
                return PlanWriter.Write(QueryPlanner.Build(context));
            });
        }
    }
}
