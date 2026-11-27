namespace DVetter.NyraQL.Tests
{
    public class FormatterTestRunner
    {
        public static IEnumerable<object[]> Cases() => DataDrivenTest.Cases("FormatterTests");

        [Theory]
        [MemberData(nameof(Cases))]
        public void Formats(string name)
        {
            DataDrivenTest.Run("FormatterTests", name, code =>
            {
                var formatted = CodeFormatter.Format(code);
                if (formatted == null)
                    return "(not formatted: syntax errors)";

                Assert.Equal(TreeWriter.Write(Parser.Parse(code)), TreeWriter.Write(Parser.Parse(formatted)));
                Assert.Equal(formatted, CodeFormatter.Format(formatted));
                return formatted;
            });
        }
    }
}
