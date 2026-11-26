using System.Runtime.CompilerServices;

namespace MyKusto.Tests
{
    public class ParseTestRunner
    {
        public static IEnumerable<object[]> Cases()
        {
            foreach (var file in Directory.EnumerateFiles(ParseTestsDir(), "*.txt").OrderBy(f => f))
                yield return new object[] { Path.GetFileNameWithoutExtension(file) };
        }

        [Theory]
        [MemberData(nameof(Cases))]
        public void Parses(string name)
        {
            var path = Path.Combine(ParseTestsDir(), name + ".txt");
            var (code, expected) = Split(File.ReadAllText(path));

            var query = Parser.Parse(code);
            var actual = TreeWriter.Write(query);

            if (Environment.GetEnvironmentVariable("MYKUSTO_UPDATE") == "1")
            {
                File.WriteAllText(path, code + "\n---\n" + actual + "\n");
                return;
            }

            Assert.Equal(expected, actual);
            Assert.Equal(code, CodeWriter.Write(query));
        }

        private static (string Code, string Expected) Split(string content)
        {
            content = content.Replace("\r\n", "\n");
            const string sep = "\n---\n";
            var i = content.IndexOf(sep, StringComparison.Ordinal);
            if (i < 0)
                throw new FormatException("Separator line '---' is missing.");
            return (content.Substring(0, i), content.Substring(i + sep.Length).TrimEnd('\n'));
        }

        private static string ParseTestsDir([CallerFilePath] string thisFile = "") =>
            Path.Combine(Path.GetDirectoryName(thisFile)!, "ParseTests");
    }
}
