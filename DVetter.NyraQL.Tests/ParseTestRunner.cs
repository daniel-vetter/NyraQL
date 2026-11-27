namespace DVetter.NyraQL.Tests
{
    public class ParseTestRunner
    {
        public static IEnumerable<object[]> Cases() => DataDrivenTest.Cases("ParseTests");

        [Theory]
        [MemberData(nameof(Cases))]
        public void Parses(string name)
        {
            DataDrivenTest.Run("ParseTests", name, code =>
            {
                var document = Parser.Parse(code);
                Assert.Equal(code, CodeWriter.Write(document));
                return TreeWriter.Write(document);
            });
        }
    }
}
