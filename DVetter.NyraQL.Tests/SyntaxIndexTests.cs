namespace DVetter.NyraQL.Tests
{
    public class SyntaxIndexTests
    {
        private const string Code = "T\n| where strlen(text: name) > 3 // Kommentar";

        [Fact]
        public void TextMatchesSource()
        {
            var index = SyntaxIndex.Build(Parser.Parse(Code));
            Assert.Equal(Code, index.Text);
        }

        [Fact]
        public void TokenSpansPointAtTokenText()
        {
            var index = SyntaxIndex.Build(Parser.Parse(Code));
            foreach (var token in index.Tokens)
            {
                var span = index.GetSpan(token);
                Assert.Equal(token.Text, Code.Substring(span.Start, span.Length));
            }
        }

        [Theory]
        [InlineData(0, "T")]
        [InlineData(1, "T")]
        [InlineData(4, "where")]
        [InlineData(8, "where")]
        [InlineData(10, "strlen")]
        [InlineData(16, "(")]
        public void FindTokenAtReturnsTokenAtOrBeforePosition(int position, string expected)
        {
            var index = SyntaxIndex.Build(Parser.Parse(Code));
            Assert.Equal(expected, index.FindTokenAt(position)?.Text);
        }

        [Fact]
        public void FindTokenAtInsideTriviaReturnsNull()
        {
            var index = SyntaxIndex.Build(Parser.Parse("a   b"));
            Assert.Null(index.FindTokenAt(2));
        }

        [Fact]
        public void LinePositionRoundtrips()
        {
            var index = SyntaxIndex.Build(Parser.Parse(Code));
            var position = Code.IndexOf("where", StringComparison.Ordinal);
            var linePosition = index.GetLinePosition(position);
            Assert.Equal(new LinePosition(1, 2), linePosition);
            Assert.Equal(position, index.GetPosition(linePosition));
        }

        [Fact]
        public void NodeSpanCoversChildrenWithoutLeadingTrivia()
        {
            var index = SyntaxIndex.Build(Parser.Parse(Code));
            var call = index.GetAll<FunctionCallExpressionNode>().Single();
            var span = index.GetSpan(call);
            Assert.Equal("strlen(text: name)", Code.Substring(span.Start, span.Length));
        }

        [Fact]
        public void ParentsAndAncestorsAreKnown()
        {
            var index = SyntaxIndex.Build(Parser.Parse(Code));
            var call = index.GetAll<FunctionCallExpressionNode>().Single();
            Assert.IsType<GreaterThanExpressionNode>(index.GetParent(call));
            Assert.Contains(index.GetAncestors(call), n => n is WhereOperatorNode);
            Assert.IsType<DocumentNode>(index.GetAncestors(call).Last());
        }
    }
}
