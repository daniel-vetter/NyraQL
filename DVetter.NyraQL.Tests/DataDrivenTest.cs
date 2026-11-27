using System.Runtime.CompilerServices;

namespace DVetter.NyraQL.Tests
{
    internal static class DataDrivenTest
    {
        public static IEnumerable<object[]> Cases(string folder)
        {
            foreach (var file in Directory.EnumerateFiles(GetDirectory(folder), "*.txt").OrderBy(f => f))
                yield return new object[] { Path.GetFileNameWithoutExtension(file) };
        }

        public static void Run(string folder, string name, Func<string, string> compute) =>
            RunAsync(folder, name, code => Task.FromResult(compute(code))).GetAwaiter().GetResult();

        public static async Task RunAsync(string folder, string name, Func<string, Task<string>> compute)
        {
            var path = Path.Combine(GetDirectory(folder), name + ".txt");
            var (code, expected) = Split(File.ReadAllText(path));
            var actual = await compute(code);

            if (Environment.GetEnvironmentVariable("NYRAQL_UPDATE") == "1")
            {
                File.WriteAllText(path, code + "\n---\n" + actual + "\n");
                return;
            }

            Assert.Equal(expected, actual);
        }

        public static string ReadCode(string folder, string name) =>
            Split(File.ReadAllText(Path.Combine(GetDirectory(folder), name + ".txt"))).Code;

        private static (string Code, string Expected) Split(string content)
        {
            content = content.Replace("\r\n", "\n");
            const string sep = "\n---\n";
            var i = content.IndexOf(sep, StringComparison.Ordinal);
            if (i < 0)
                throw new FormatException("Separator line '---' is missing.");
            return (content.Substring(0, i), content.Substring(i + sep.Length).TrimEnd('\n'));
        }

        private static string GetDirectory(string folder, [CallerFilePath] string thisFile = "") =>
            Path.Combine(Path.GetDirectoryName(thisFile)!, folder);
    }
}
