namespace DVetter.NyraQL.Tests
{
    public class LanguageServiceTestRunner
    {
        private static readonly LanguageService Service = new(TestModel.Model);

        public static IEnumerable<object[]> CompletionCases() => DataDrivenTest.Cases("CompletionTests");
        public static IEnumerable<object[]> HoverCases() => DataDrivenTest.Cases("HoverTests");
        public static IEnumerable<object[]> SemanticTokenCases() => DataDrivenTest.Cases("SemanticTokenTests");
        public static IEnumerable<object[]> SignatureHelpCases() => DataDrivenTest.Cases("SignatureHelpTests");

        [Theory]
        [MemberData(nameof(SignatureHelpCases))]
        public void HelpsWithSignatures(string name)
        {
            DataDrivenTest.Run("SignatureHelpTests", name, input =>
            {
                var (code, offset) = SplitCursor(input);
                var help = Service.GetSignatureHelp(code, offset);
                if (help == null)
                    return "(no signature help)";

                var active = help.ActiveParameter >= 0 && help.ActiveParameter < help.Parameters.Count ? help.Parameters[help.ActiveParameter].Label : "(none)";
                return $"{help.Label}\nactive: {active}";
            });
        }

        [Theory]
        [MemberData(nameof(CompletionCases))]
        public void Completes(string name)
        {
            DataDrivenTest.Run("CompletionTests", name, input =>
            {
                var (code, offset) = SplitCursor(input);
                var items = Service.GetCompletions(code, offset);
                if (items.Count == 0)
                    return "(no completions)";

                var replaced = code.Substring(items[0].Start, items[0].Length);
                return $"replace \"{replaced}\"\n" + string.Join("\n", items.Select(i => $"{i.Kind.ToString().ToLowerInvariant()} {i.Label} -> {i.InsertText}"));
            });
        }

        [Theory]
        [MemberData(nameof(HoverCases))]
        public void Hovers(string name)
        {
            DataDrivenTest.Run("HoverTests", name, input =>
            {
                var (code, offset) = SplitCursor(input);
                var hover = Service.GetHover(code, offset);
                return hover == null ? "(no hover)" : $"on \"{code.Substring(hover.Start, hover.Length)}\"\n{hover.Markdown}";
            });
        }

        [Theory]
        [MemberData(nameof(SemanticTokenCases))]
        public void Classifies(string name)
        {
            DataDrivenTest.Run("SemanticTokenTests", name, code =>
                string.Join("\n", Service.GetSemanticTokens(code).Select(t => $"{t.Kind.ToString().ToLowerInvariant()} \"{code.Substring(t.Start, t.Length)}\"")));
        }

        [Fact]
        public void TestDiagnosticsOfMissingNodesAreVisible()
        {
            var diagnostics = Service.GetDiagnostics("transactions | where");
            var diagnostic = Assert.Single(diagnostics);
            Assert.Equal("Expression expected after 'where'", diagnostic.Message);
            Assert.Equal((19, 1), (diagnostic.Start, diagnostic.Length));
        }

        [Fact]
        public void TestDiagnosticsCoverTheNode()
        {
            var diagnostic = Assert.Single(Service.GetDiagnostics("transactions | where nope > 1"));
            Assert.Equal((21, 4), (diagnostic.Start, diagnostic.Length));
        }

        private static (string Code, int Offset) SplitCursor(string input)
        {
            var offset = input.IndexOf('$');
            Assert.True(offset >= 0, "Cursor marker '$' is missing");
            return (input.Remove(offset, 1), offset);
        }
    }
}
