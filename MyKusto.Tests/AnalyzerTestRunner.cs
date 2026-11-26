namespace MyKusto.Tests
{
    public class AnalyzerTestRunner
    {
        private static readonly FunctionCatalog Functions = new(
        [
            new FunctionDefinition("strlen", [new ParameterDefinition("text")]),
            new FunctionDefinition("substring", [new ParameterDefinition("text"), new ParameterDefinition("start"), new ParameterDefinition("length", IsRequired: false)]),
            new FunctionDefinition("render", [new ParameterDefinition("title", IsRequired: false)]),
        ]);

        public static IEnumerable<object[]> Cases() => DataDrivenTest.Cases("AnalyzerTests");

        [Theory]
        [MemberData(nameof(Cases))]
        public void Analyzes(string name)
        {
            DataDrivenTest.Run("AnalyzerTests", name, code =>
            {
                var document = Parser.Parse(code);
                var index = SyntaxIndex.Build(document);
                var diagnostics = SemanticAnalyzer.Analyze(new AnalysisContext(document, index, Functions));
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
