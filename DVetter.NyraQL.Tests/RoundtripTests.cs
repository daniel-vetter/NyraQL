namespace DVetter.NyraQL.Tests
{
    public class RoundtripTests
    {
        [Theory]
        [InlineData("1")]
        [InlineData("1 + 2")]
        [InlineData("  1+2*3 ")]
        [InlineData("3.5 / x")]
        [InlineData("(a + b) // Kommentar\n  * 3.5")]
        [InlineData("x - y - z // am Ende")]
        [InlineData("\r\n\t(  ( a ) )\r\n")]
        [InlineData("// nur vorne\n1")]
        public void ValidInput_RoundtripsWithoutErrors(string code)
        {
            var query = Parser.Parse(code);
            Assert.False(TestHelper.HasErrors(query));
            Assert.Equal(code, CodeWriter.Write(query));
        }

        [Theory]
        [InlineData("")]
        [InlineData("1 +")]
        [InlineData("(1")]
        [InlineData("1 2")]
        [InlineData("#")]
        [InlineData(") ( + \r\n #")]
        public void InvalidInput_RoundtripsWithErrors(string code)
        {
            var query = Parser.Parse(code);
            Assert.True(TestHelper.HasErrors(query));
            Assert.Equal(code, CodeWriter.Write(query));
        }
    }
}
