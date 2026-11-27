using Microsoft.Data.Sqlite;

namespace DVetter.NyraQL.Tests
{
    public class SourceFilterDifferentialTests
    {
        private static readonly TableData Stuff = new(
            [
                new ColumnDefinition("id", DataType.Long),
                new ColumnDefinition("value", DataType.Long),
                new ColumnDefinition("kind", DataType.String),
                new ColumnDefinition("day", DataType.DateTime),
            ],
            Enumerable.Range(0, 40)
                .Select(i => (IReadOnlyList<object?>)
                [
                    (long)i,
                    i % 7 == 3 ? null : (long)(i * 37 % 23),
                    i % 5 == 4 ? null : new[] { "a", "b", "c" }[i % 3],
                    new DateTime(2026, 1, 1).AddDays(i * 3),
                ])
                .ToList());

        private static readonly TableData Labels = new(
            [new ColumnDefinition("purpose", DataType.String), new ColumnDefinition("rank", DataType.Long)],
            [["Supermarkt", 1L], ["abo", 2L], ["Miete Januar", 3L], [null, 4L]]);

        private static readonly string[] Conditions =
        [
            "value > 10", "value >= 10", "value < 10", "value <= 10", "value == 10", "value != 10",
            "10 < value", "10 <= value", "10 > value", "10 >= value", "10 == value", "10 != value",
            "value == null", "value != null", "kind == \"a\"", "kind != \"a\"", "kind == null",
            "kind in (\"a\", \"c\")", "kind in (\"b\", null)", "value in (1, 2, 3, 20)", "not kind in (\"a\")", "kind !in (\"a\")",
            "day >= datetime(2026-02-01)", "day < datetime(2026-03-01) + 10d", "day > @from", "datetime(2026-04-01) >= day",
            "value > @limit", "value + 1 > 10", "value > id", "value > 5 or kind == \"b\"", "(value > 5)", "(value) < 15",
            "value > strlen(kind)", "id % 2 == 0", "value > 2 and kind != \"c\"", "id in (stuff | where value > 15 | project id)",
        ];

        private static readonly string[] Reshapes =
        [
            "extend twice = value * 2", "extend value = value * 2", "extend value = id", "extend kind = \"a\"",
            "project id, value, kind, day", "project id, value = id, kind, day", "project id = value, value = id, kind, day",
            "project-rename value = id, id = value", "project-away day | extend day = datetime(2026-02-15)",
            "sort by id asc", "take 30", "summarize value = max(value), id = min(id) by kind, day",
        ];

        private static readonly IReadOnlyDictionary<string, object?> Parameters = new Dictionary<string, object?>
        {
            ["limit"] = 8L,
            ["from"] = new DateTime(2026, 2, 10),
        };

        private sealed class Log
        {
            public List<(string Table, TableSourceContext Context)> Loads { get; } = [];
        }

        private static QueryEngine Create(bool applyFilters, Log? log = null) => QueryEngine.Create(SqlDialect.Sqlite)
            .AddTable("stuff", t => t
                .Load(context => Load("stuff", Stuff, context, applyFilters, log))
                .Column("id", DataType.Long)
                .Column("value", DataType.Long)
                .Column("kind", DataType.String)
                .Column("day", DataType.DateTime))
            .AddTable("labels", t => t
                .Load(context => Load("labels", Labels, context, applyFilters, log))
                .Column("purpose", DataType.String)
                .Column("rank", DataType.Long))
            .AddTable("transactions", t => t
                .Sql("SELECT * FROM tbl_buchungen")
                .Column("amount", DataType.Decimal, sqlName: "betrag")
                .Column("purpose", DataType.String, sqlName: "zweck"))
            .AddParameter("limit", DataType.Long)
            .AddParameter("from", DataType.DateTime)
            .Build();

        private static TableStream Load(string name, TableData data, TableSourceContext context, bool applyFilters, Log? log)
        {
            if (log != null)
            {
                lock (log)
                    log.Loads.Add((name, context));
            }
            if (!applyFilters)
                return data.ToStream();

            var ordinals = context.Columns.Select(c => TableStream.GetOrdinal(data.Columns, c)).ToArray();
            var rows = data.Rows
                .Where(row => context.Filters.All(f => Matches(f, row[TableStream.GetOrdinal(data.Columns, f.Column)])))
                .Select(row => (IReadOnlyList<object?>)ordinals.Select(i => row[i]).ToArray())
                .ToList();
            return new TableData(ordinals.Select(i => data.Columns[i]).ToList(), rows).ToStream();
        }

        private static bool Matches(SourceFilter filter, object? value) => filter.Operator switch
        {
            FilterOperator.Equal => Same(value, filter.Value),
            FilterOperator.NotEqual => !Same(value, filter.Value),
            FilterOperator.In => filter.Values.Any(v => Same(value, v)),
            _ when value == null || filter.Value == null => false,
            FilterOperator.LessThan => Compare(value, filter.Value) < 0,
            FilterOperator.LessThanOrEqual => Compare(value, filter.Value) <= 0,
            FilterOperator.GreaterThan => Compare(value, filter.Value) > 0,
            _ => Compare(value, filter.Value) >= 0,
        };

        private static bool Same(object? left, object? right) =>
            left == null || right == null ? left == null && right == null : Compare(left, right) == 0;

        private static int Compare(object left, object right) => (left, right) switch
        {
            (string a, string b) => string.CompareOrdinal(a, b),
            (DateTime a, DateTime b) => a.CompareTo(b),
            _ => Convert.ToDecimal(left).CompareTo(Convert.ToDecimal(right)),
        };

        private static async Task<string> RunAsync(QueryEngine engine, string code, SqliteConnection? connection = null)
        {
            var result = await engine.RunAsync(code, connection, Parameters);
            Assert.True(result.IsSuccess, $"{code}\n{result.Error}\n{string.Join("\n", result.Diagnostics.Select(d => d.Message))}");
            return ResultWriter.Write(result.Value);
        }

        private static string Generate(Random random)
        {
            var stages = new List<string> { "stuff" };
            var count = random.Next(1, 5);
            for (var i = 0; i < count; i++)
            {
                if (random.Next(4) == 0)
                    stages.Add(Reshapes[random.Next(Reshapes.Length)]);
                var conjuncts = Enumerable.Range(0, random.Next(1, 4)).Select(_ => Conditions[random.Next(Conditions.Length)]);
                stages.Add("where " + string.Join(" and ", conjuncts));
            }
            return string.Join(" | ", stages) + " | sort by id asc";
        }

        [Fact]
        public async Task TestFilteringSourceGivesTheSameResult()
        {
            var ignoring = Create(applyFilters: false);
            var log = new Log();
            var filtering = Create(applyFilters: true, log);
            var random = new Random(4711);
            var iterations = int.TryParse(Environment.GetEnvironmentVariable("NYRAQL_FUZZ_ITERATIONS"), out var n) ? n : 500;
            var checkedQueries = 0;

            for (var i = 0; i < iterations; i++)
            {
                var code = Generate(random);
                if (ignoring.Prepare(code).Diagnostics.Count > 0)
                    continue;

                Assert.Equal(await RunAsync(ignoring, code), await RunAsync(filtering, code));
                checkedQueries++;
            }

            Assert.True(checkedQueries > iterations / 2, $"Only {checkedQueries} of {iterations} generated queries were valid");
            Assert.Contains(log.Loads, l => l.Context.Filters.Count > 2);
        }

        [Theory]
        [InlineData("stuff | project id, value = id | where value > 30")]
        [InlineData("stuff | extend value = value * 2 | where value > 30 | project id, value")]
        [InlineData("stuff | project-rename value = id, id = value | where value > 30 | sort by value asc")]
        [InlineData("stuff | extend kind = \"a\" | where kind == \"a\" | count")]
        [InlineData("stuff | summarize value = max(value) by kind | where value > 3 | sort by kind asc")]
        [InlineData("stuff | take 10 | where value > 10")]
        [InlineData("stuff | sort by value desc | take 5 | where kind == \"a\"")]
        public async Task TestReshapedColumnsDoNotLeakIntoFilters(string code)
        {
            Assert.Equal(await RunAsync(Create(applyFilters: false), code), await RunAsync(Create(applyFilters: true), code));
        }

        [Fact]
        public async Task TestRenamedColumnGetsNoFilter()
        {
            var log = new Log();
            await RunAsync(Create(applyFilters: false, log), "stuff | project id, value = id | where value > 30");
            Assert.DoesNotContain(log.Loads.Single().Context.Filters, f => f.Column == "value");
        }

        [Fact]
        public async Task TestEachScanGetsItsOwnFilters()
        {
            var log = new Log();
            var engine = Create(applyFilters: true, log);
            await RunAsync(engine, "stuff | where value > 10 and id in (stuff | where kind == \"a\" | project id) | union (stuff | where id == 1 | project id, value) | union (labels | where rank <= 2) | count");

            string Describe(TableSourceContext context) => string.Join(" & ", context.Filters.Select(f => $"{f.Column} {f.Operator} {f.Value}"));
            var loads = log.Loads.Select(l => $"{l.Table}: {Describe(l.Context)}").Order(StringComparer.Ordinal).ToList();
            Assert.Equal(
                [
                    "labels: rank LessThanOrEqual 2",
                    "stuff: id Equal 1",
                    "stuff: kind Equal a",
                    "stuff: value GreaterThan 10",
                ],
                loads);
        }

        [Fact]
        public async Task TestMemoryTableJoinedToSqlTableGetsFilters()
        {
            var log = new Log();
            const string code = "transactions | where amount < 100 | join (labels | where rank <= 2 and purpose != \"x\") on purpose | project purpose, amount, rank | sort by rank asc";
            await using var connection = await SqliteTestDatabase.CreateAsync();

            var expected = await RunAsync(Create(applyFilters: false), code, connection);
            var actual = await RunAsync(Create(applyFilters: true, log), code, connection);

            Assert.Equal("purpose | amount | rank\n\"Supermarkt\" | 54.9 | 1\n\"abo\" | 9.99 | 2", actual);
            Assert.Equal(expected, actual);
            var load = Assert.Single(log.Loads);
            Assert.Equal("labels", load.Table);
            Assert.Equal([FilterOperator.NotEqual, FilterOperator.LessThanOrEqual], load.Context.Filters.Select(f => f.Operator).Order());
        }

        [Theory]
        [InlineData("value != 10", "value", FilterOperator.NotEqual)]
        [InlineData("value < 10", "value", FilterOperator.LessThan)]
        [InlineData("value == 10", "value", FilterOperator.Equal)]
        [InlineData("10 <= value", "value", FilterOperator.GreaterThanOrEqual)]
        [InlineData("10 >= value", "value", FilterOperator.LessThanOrEqual)]
        [InlineData("10 > value", "value", FilterOperator.LessThan)]
        [InlineData("10 == value", "value", FilterOperator.Equal)]
        [InlineData("10 != value", "value", FilterOperator.NotEqual)]
        public async Task TestOperators(string condition, string column, FilterOperator expected)
        {
            var log = new Log();
            await RunAsync(Create(applyFilters: false, log), $"stuff | where {condition}");
            var filter = Assert.Single(log.Loads.Single().Context.Filters);
            Assert.Equal((column, expected, 10L), (filter.Column, filter.Operator, filter.Value));
        }

        [Theory]
        [InlineData("stuff | where value > 1 / 0")]
        [InlineData("stuff | where value in (1, 2 / 0)")]
        public async Task TestFailingConstantGivesNoFilterButStillFails(string code)
        {
            var log = new Log();
            var result = await Create(applyFilters: false, log).RunAsync(code);

            Assert.False(result.IsSuccess);
            Assert.Contains("ivision by zero", result.Error);
            Assert.Empty(log.Loads.Single().Context.Filters);
        }

        [Fact]
        public async Task TestParallelRunsDoNotInterfere()
        {
            var engine = Create(applyFilters: true);
            var queries = Enumerable.Range(0, 200)
                .Select(i => (Code: $"stuff | where id >= {i % 40} and value > @limit | summarize n = count(), top = max(id)", Limit: (long)(i % 9)))
                .ToList();

            async Task<string> RunOneAsync((string Code, long Limit) query)
            {
                await Task.Yield();
                var result = await engine.RunAsync(query.Code, parameters: new Dictionary<string, object?> { ["limit"] = query.Limit });
                Assert.True(result.IsSuccess, result.Error);
                return ResultWriter.Write(result.Value);
            }

            var sequential = new List<string>();
            foreach (var query in queries)
                sequential.Add(await RunOneAsync(query));
            var parallel = await Task.WhenAll(queries.Select(query => Task.Run(() => RunOneAsync(query))));

            Assert.Equal(sequential, parallel);
        }
    }
}
