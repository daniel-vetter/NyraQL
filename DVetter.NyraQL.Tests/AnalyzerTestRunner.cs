namespace DVetter.NyraQL.Tests
{
    public class AnalyzerTestRunner
    {
        public static IEnumerable<object[]> Cases() => DataDrivenTest.Cases("AnalyzerTests");

        [Theory]
        [MemberData(nameof(Cases))]
        public void Analyzes(string name)
        {
            DataDrivenTest.Run("AnalyzerTests", name, code =>
            {
                var document = Parser.Parse(code);
                var index = SyntaxIndex.Build(document);
                var diagnostics = SemanticAnalyzer.Analyze(new AnalysisContext(document, index, TestModel.Model));
                if (diagnostics.Count == 0)
                    return "(no diagnostics)";

                return string.Join("\n", diagnostics.Select(d =>
                {
                    var position = index.GetLinePosition(index.GetSpan(d.Node).Start);
                    return $"({position.Line + 1},{position.Character + 1}): {d.Message}";
                }));
            });
        }
    }
}
