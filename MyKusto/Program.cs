namespace MyKusto
{
    internal class Program
    {
        static void Main(string[] args)
        {
            string[] samples =
            [
                "1 + 2",
                "  1+2*3 ",
                "(a + b) // Kommentar\n  * 3.5",
                "x - y - z // am Ende",
            ];

            foreach (var code in samples)
            {
                var query = Parser.Parse(code);
                var roundtrip = CodeWriter.Write(query);
                Console.WriteLine($"{(roundtrip == code ? "OK    " : "FEHLER")} \"{Escape(roundtrip)}\"");
                Console.WriteLine(TreeWriter.Write(query));
            }
        }

        private static string Escape(string s) => s.Replace("\r", "\\r").Replace("\n", "\\n");
    }
}
