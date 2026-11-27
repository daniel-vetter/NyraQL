using System.Text;

namespace DVetter.NyraQL.Tests
{
    public class FuzzTests
    {
        private static readonly string[] Samples =
        [
            "transactions | where amount > 100 and purpose contains \"Miete\" | project amount, purpose",
            "transactions\n| extend len = strlen(text: purpose), s = substring(text: purpose, start: 1, length: 3)\n| where len > 3 // Kommentar\n| sort by len desc, purpose\n| take 5",
            "transactions | where bookedAt > ago(90d) and bookedAt < datetime(2026-02-01 12:00) | extend neg = -amount",
            "transactions | summarize n = count(), total = sum(value: amount), avg(value: amount) by purpose, late = bookedAt > now() | where n > 1",
            "(transactions | where not (amount < 10 or purpose =~ 'abo')) | dedupe() | render(title: \"x\")",
            "users | where name startswith \"A\" | project n = name",
            "let m = 100; let t = transactions | where amount > m;\nt | where purpose in (categories | where budget > m | project purpose) | take 3",
        ];
        private static readonly string[] Vocabulary =
        [
            "transactions", "users", "amount", "purpose", "bookedAt", "name", "x", "|", "where", "project", "extend", "summarize", "by",
            "sort", "asc", "desc", "take", "and", "or", "not", "contains", "startswith", "endswith", "(", ")", ",", ":", "=", "==", "!=",
            "=~", "!~", "<", "<=", ">", ">=", "+", "-", "*", "/", "%", "1", "2.5", "90d", "1.5h", "99999999999999999999", "9223372036854775807", "99999999999999999d", "0.000000000000000000000000001ms", "\"a\"", "'b'", "\"", "datetime(",
            "2026-01-01", "strlen(", "substring(", "ago(", "now()", "count()", "sum(", "value:", "text:", "start:", "render(", "dedupe()",
            "in", "true", "false", "null", "iff(", "coalesce(", "round(", "tostring(", "tolong(", "isnull(", "replace(", "condition:",
            "then:", "else:", "@minAmount", "@since", "@window", "@", "@nope", "top", "distinct", "count", "join", "left", "inner", "on",
            "categories", "category", "budget", "bin(", "size:", "startofmonth(", "getyear(", "project-away", "project-rename", "union", "+ \"x\"", "in (categories | project purpose)", "format_datetime(", "format:", "\"yyyy-MM\"", "kpis(", "kpi(", "title:", "first:", "sequence(count: 3)", "!contains", "!startswith", "!endswith", "!in", "!", "let", ";", "let x = 1;", "let t = categories | where budget > x;", "t",
            "// c\n", "\n", " ", "  ",
        ];
        private static readonly string Alphabet = "abcxyz_019 \t\n\r|()=,:<>!~+-*/%\"'.\\#@äß👍";

        [Fact]
        public void TestMutatedSamples() => Run(1, Iterations(1500), random => Mutate(random, Samples[random.Next(Samples.Length)]));

        [Fact]
        public void TestRandomTokens() => Run(2, Iterations(1500), random =>
            string.Concat(Enumerable.Range(0, random.Next(1, 25)).Select(_ => Vocabulary[random.Next(Vocabulary.Length)] + (random.Next(3) == 0 ? "" : " "))));

        [Fact]
        public void TestRandomCharacters() => Run(3, Iterations(1500), random =>
        {
            var text = new StringBuilder();
            var length = random.Next(0, 40);
            while (text.Length < length)
            {
                var index = random.Next(Alphabet.Length);
                text.Append(char.IsHighSurrogate(Alphabet[index]) ? Alphabet.Substring(index, 2) : char.IsLowSurrogate(Alphabet[index]) ? "x" : Alphabet[index].ToString());
            }
            return text.ToString();
        });

        private static int Iterations(int defaultCount) =>
            int.TryParse(Environment.GetEnvironmentVariable("NYRAQL_FUZZ_ITERATIONS"), out var count) ? count : defaultCount;

        private static string Mutate(Random random, string sample)
        {
            var text = new StringBuilder(sample);
            var mutations = random.Next(1, 4);
            for (var i = 0; i < mutations; i++)
            {
                var position = random.Next(text.Length + 1);
                switch (random.Next(4))
                {
                    case 0 when text.Length > 0:
                        text.Remove(Math.Min(position, text.Length - 1), Math.Min(random.Next(1, 6), text.Length - Math.Min(position, text.Length - 1)));
                        break;
                    case 1:
                        text.Insert(position, Vocabulary[random.Next(Vocabulary.Length)]);
                        break;
                    case 2:
                        text.Insert(position, Alphabet[random.Next(Alphabet.Length - 2)]);
                        break;
                    default:
                        text.Length = Math.Min(text.Length, position);
                        break;
                }
            }
            return text.ToString();
        }

        private static void Run(int seed, int iterations, Func<Random, string> generate)
        {
            var random = new Random(seed);
            for (var i = 0; i < iterations; i++)
            {
                var code = generate(random);
                var offset = random.Next(code.Length + 1);
                var check = Task.Run(() => Check(code, offset));
                if (!check.Wait(TimeSpan.FromSeconds(10)))
                    Assert.Fail($"Timeout (seed {seed}, iteration {i}) for input: {Escape(code)}");
                if (check.Exception is { } exception)
                    Assert.Fail($"Seed {seed}, iteration {i}, input {Escape(code)}, offset {offset}:\n{exception.InnerException}");
            }
        }

        private static void Check(string code, int offset)
        {
            var document = Parser.Parse(code);
            Assert.Equal(code, CodeWriter.Write(document));
            var index = SyntaxIndex.Build(document);
            Assert.Equal(code, index.Text);
            var tree = TreeWriter.Write(document);

            if (CodeFormatter.Format(code) is { } formatted)
            {
                Assert.Equal(tree, TreeWriter.Write(Parser.Parse(formatted)));
                Assert.Equal(formatted, CodeFormatter.Format(formatted));
            }

            var service = new LanguageService(TestModel.Model);
            service.GetDiagnostics(code);
            service.GetSemanticTokens(code);
            service.GetCompletions(code, offset);
            service.GetHover(code, offset);
            service.GetSignatureHelp(code, offset);

            var query = new QueryEngine(TestModel.Model, TestModel.Mapping).Prepare(code);
            if (!query.CanExecute)
                return;

            PlanWriter.Write(query.Plan!);
            try
            {
                var result = query.Plan!.Plan.Stages.Count == 0 ? null : InMemoryExecutor.ExecuteAsync(TestModel.Model, query.Plan.Plan.Stages, null, TestModel.GetData, parameters: QueryParameters.Normalize(TestModel.Model, TestModel.ParameterValues), subqueries: query.Plan.Plan.Subqueries).AsTask().GetAwaiter().GetResult();
                TableStream.MaterializeAsync(result).AsTask().GetAwaiter().GetResult();
            }
            catch (QueryRuntimeException)
            {
            }
        }

        private static string Escape(string text) =>
            "\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "\\r").Replace("\t", "\\t") + "\"";
    }
}
