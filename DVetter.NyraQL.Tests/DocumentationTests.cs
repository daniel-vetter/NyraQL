using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace DVetter.NyraQL.Tests
{
    public partial class DocumentationTests
    {
        public static IEnumerable<object[]> Examples() =>
            ExampleBlock().Matches(File.ReadAllText(GetPath()).Replace("\r\n", "\n")).Select(m => new object[] { m.Groups[1].Value.TrimEnd('\n') });

        [Theory]
        [MemberData(nameof(Examples))]
        public async Task ExampleRuns(string code)
        {
            var engine = new QueryEngine(TestModel.Model, TestModel.Mapping);
            var query = engine.Prepare(code);
            Assert.Empty(query.Diagnostics.Select(d => d.Message));
            Assert.True(query.CanExecute, query.Error);
            var result = await engine.ExecuteInMemoryAsync(query, TestModel.GetData, TestModel.ParameterValues);
            await TableStream.MaterializeAsync(result);
        }

        [GeneratedRegex(@"```nyraql\n(.*?)```", RegexOptions.Singleline)]
        private static partial Regex ExampleBlock();

        private static string GetPath([CallerFilePath] string thisFile = "") =>
            Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "docs", "Language.md");
    }
}
