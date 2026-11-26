namespace MyKusto.Tests
{
    public class AnalyzerTestRunner
    {
        private static readonly LanguageModel Model = new(
            tables:
            [
                new TableDefinition("transactions",
                [
                    new ColumnDefinition("amount", ScalarType.Decimal),
                    new ColumnDefinition("purpose", ScalarType.String),
                    new ColumnDefinition("bookedAt", ScalarType.DateTime),
                ]),
                new TableDefinition("users",
                [
                    new ColumnDefinition("name", ScalarType.String),
                ]),
            ],
            functions:
            [
                new FunctionDefinition("strlen", [new ParameterDefinition("text", ScalarType.String)], ScalarType.Long),
                new FunctionDefinition("substring",
                [
                    new ParameterDefinition("text", ScalarType.String),
                    new ParameterDefinition("start", ScalarType.Long),
                    new ParameterDefinition("length", ScalarType.Long, IsRequired: false),
                ], ScalarType.String),
                new FunctionDefinition("render", [new ParameterDefinition("title", ScalarType.String, IsRequired: false)]),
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
                var diagnostics = SemanticAnalyzer.Analyze(new AnalysisContext(document, index, Model));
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
