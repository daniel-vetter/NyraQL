namespace DVetter.NyraQL.Tests
{
    public class PostgresEmitterTestRunner
    {
        public static IEnumerable<object[]> Cases() => DataDrivenTest.Cases("PostgresEmitterTests");

        [Fact]
        public void TestMappingCoversModel()
        {
            Assert.Empty(TestModel.Mapping.Validate(TestModel.Model));
        }

        [Theory]
        [MemberData(nameof(Cases))]
        public void Emits(string name)
        {
            DataDrivenTest.Run("PostgresEmitterTests", name, code =>
            {
                var document = Parser.Parse(code);
                var context = new AnalysisContext(document, SyntaxIndex.Build(document), TestModel.Model);
                Assert.Empty(SemanticAnalyzer.Analyze(context));

                try
                {
                    var query = PostgresEmitter.Emit(context, TestModel.Mapping);
                    var parameters = query.Parameters.Select((p, i) => $"-- ${i + 1} = {Format(p)}");
                    return string.Join("\n", [query.Sql, .. parameters]);
                }
                catch (NotSupportedException e)
                {
                    return "(not supported) " + e.Message;
                }
            });
        }

        private static string Format(object? value) => value switch
        {
            null => "null",
            string s => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "\\r").Replace("\t", "\\t") + "\"",
            _ => value.ToString() ?? "",
        };
    }
}
