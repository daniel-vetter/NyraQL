using Microsoft.Data.Sqlite;
using Npgsql;

namespace DVetter.NyraQL.Tests
{
    public class PagingTests
    {
        private const string Sorted = "transactions | sort by bookedAt asc, amount asc | project purpose, amount";

        private static QueryEngine Create(ExecutionLimits? limits = null, List<int>? loads = null)
        {
            var builder = QueryEngine.Create(SqlDialect.Sqlite)
                .AddTable("transactions", t => t
                    .Sql("SELECT * FROM tbl_buchungen")
                    .Column("amount", DataType.Decimal, sqlName: "betrag")
                    .Column("purpose", DataType.String, sqlName: "zweck")
                    .Column("bookedAt", DataType.DateTime, sqlName: "gebucht_am"))
                .AddTable("numbers", t => t
                    .Load(_ => new TableStream([new ColumnDefinition("n", DataType.Long)], CountAsync(loads)))
                    .Column("n", DataType.Long))
                .AddFunction("shout", f => f
                    .Parameter("text", DataType.String)
                    .Returns(DataType.String)
                    .Implementation(i => i.Get<string>("text")?.ToUpperInvariant()))
                .AddFunction("chart", f => f
                    .TableInput()
                    .Returns(DataType.Opaque("Chart"))
                    .Implementation(async i => $"chart of {(await i.Table.ToTableDataAsync(i.CancellationToken)).Rows.Count} rows"));
            return (limits == null ? builder : builder.WithLimits(limits)).Build();
        }

        private static async IAsyncEnumerable<IReadOnlyList<object?>> CountAsync(List<int>? loads)
        {
            for (var n = 1; n <= 25; n++)
            {
                loads?.Add(n);
                await Task.Yield();
                yield return [(long)n];
            }
        }

        private static async Task<QueryResult> RunAsync(QueryEngine engine, string code, QueryPage? page, SqliteConnection? connection = null)
        {
            var result = await engine.RunAsync(code, connection, page: page);
            Assert.True(result.IsSuccess, result.Error);
            return result;
        }

        private static IReadOnlyList<string> Rows(QueryResult result) => ResultWriter.WriteRows((TableData)result.Value!).ToList();

        [Fact]
        public async Task TestPagesAddUpToTheWholeResult()
        {
            var engine = Create();
            await using var connection = await SqliteTestDatabase.CreateAsync();
            var all = Rows(await RunAsync(engine, Sorted, null, connection));
            Assert.Equal(8, all.Count);

            var first = await RunAsync(engine, Sorted, new QueryPage(0, 3), connection);
            var second = await RunAsync(engine, Sorted, new QueryPage(3, 3), connection);
            var third = await RunAsync(engine, Sorted, new QueryPage(6, 3), connection);

            Assert.Equal([3, 3, 2], new[] { first, second, third }.Select(r => Rows(r).Count));
            Assert.Equal([true, true, false], new[] { first, second, third }.Select(r => r.HasMore));
            Assert.Equal(all, [.. Rows(first), .. Rows(second), .. Rows(third)]);
        }

        [Fact]
        public async Task TestLastFullPageHasNoMore()
        {
            var engine = Create();
            await using var connection = await SqliteTestDatabase.CreateAsync();

            var exact = await RunAsync(engine, Sorted, new QueryPage(4, 4), connection);
            var beyond = await RunAsync(engine, Sorted, new QueryPage(8, 4), connection);
            var unpaged = await RunAsync(engine, Sorted, null, connection);

            Assert.Equal((4, false), (Rows(exact).Count, exact.HasMore));
            Assert.Equal((0, false), (Rows(beyond).Count, beyond.HasMore));
            Assert.False(unpaged.HasMore);
        }

        [Theory]
        [InlineData(Sorted)]
        [InlineData("transactions | sort by bookedAt asc, amount asc | extend loud = shout(purpose) | project loud, amount")]
        public async Task TestPageIsReadInTheDatabase(string code)
        {
            var engine = Create(new ExecutionLimits(MaxDatabaseRows: 4));
            await using var connection = await SqliteTestDatabase.CreateAsync();

            var whole = await engine.RunAsync(code, connection);
            Assert.False(whole.IsSuccess);

            var page = await RunAsync(engine, code, new QueryPage(3, 3), connection);
            Assert.Equal((3, true), (Rows(page).Count, page.HasMore));
        }

        [Fact]
        public async Task TestPageStopsReadingAMemoryTable()
        {
            var loads = new List<int>();
            var engine = Create(loads: loads);

            var page = await RunAsync(engine, "numbers | where n % 2 == 0 | extend twice = n * 2", new QueryPage(2, 3));

            Assert.Equal(["6 | 12", "8 | 16", "10 | 20"], Rows(page));
            Assert.True(page.HasMore);
            Assert.Equal(12, loads.Count);
        }

        [Fact]
        public async Task TestPageRespectsTakeInTheScript()
        {
            var engine = Create();

            var page = await RunAsync(engine, "numbers | take 5", new QueryPage(3, 3));

            Assert.Equal(["4", "5"], Rows(page));
            Assert.False(page.HasMore);
        }

        [Theory]
        [InlineData("numbers | chart()", "chart of 25 rows")]
        [InlineData("let a = 5; a + 1", 6L)]
        public async Task TestPageIsIgnoredWithoutATable(string code, object expected)
        {
            var result = await RunAsync(Create(), code, new QueryPage(10, 5));

            Assert.Equal(expected, result.Value);
            Assert.False(result.HasMore);
        }

        [Fact]
        public async Task TestPageMayBeAsLargeAsTheResultLimit()
        {
            var engine = Create(new ExecutionLimits(MaxResultRows: 3));

            var unpaged = await engine.RunAsync("numbers");
            Assert.False(unpaged.IsSuccess);

            var page = await RunAsync(engine, "numbers", new QueryPage(0, 3));
            Assert.Equal((3, true), (Rows(page).Count, page.HasMore));

            await Assert.ThrowsAsync<ArgumentException>(() => engine.RunAsync("numbers", page: new QueryPage(0, 4)));
        }

        [Theory]
        [InlineData(-1, 5)]
        [InlineData(0, 0)]
        public async Task TestRejectsInvalidPage(long offset, int size)
        {
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => Create().RunAsync("numbers", page: new QueryPage(offset, size)));
        }

        [Fact]
        public void TestReturnTypeDescribesTheResult()
        {
            var engine = Create();

            var table = Assert.IsType<TableType>(engine.Prepare("transactions | summarize total = sum(amount) by purpose").ReturnType);
            Assert.Equal(["purpose: string", "total: decimal"], table.Columns!.Select(c => $"{c.Name}: {c.Type}"));
            Assert.Equal("Chart", Assert.IsType<OpaqueType>(engine.Prepare("numbers | chart()").ReturnType).Name);
            Assert.Same(DataType.Long, engine.Prepare("let a = 5; a + 1").ReturnType);
            Assert.Same(DataType.String, engine.Prepare("shout(\"a\")").ReturnType);
            Assert.Null(engine.Prepare("numbers | where missing > 1").ReturnType);
        }

        [Fact]
        public async Task TestPreparedPageIsVisibleAndRuns()
        {
            var engine = Create();
            await using var connection = await SqliteTestDatabase.CreateAsync();

            var query = engine.Prepare(Sorted, new QueryPage(3, 3));
            Assert.Equal(new QueryPage(3, 3), query.Page);
            Assert.Contains("LIMIT 4 OFFSET 3", query.Sql!.Sql);
            Assert.Contains("Take 4 offset 3", PlanWriter.WriteStageText(query.Plan!.Plan.Stages[^1]));

            var prepared = await engine.RunAsync(query, connection);
            var direct = await engine.RunAsync(Sorted, connection, page: new QueryPage(3, 3));
            var other = await engine.RunAsync(query, connection, page: new QueryPage(0, 2));

            Assert.Equal(Rows(direct), Rows(prepared));
            Assert.True(prepared.HasMore);
            Assert.Equal(2, Rows(other).Count);
            Assert.Null(engine.Prepare("numbers | chart()", new QueryPage(3, 3)).Page);
            Assert.Throws<ArgumentException>(() => Create(new ExecutionLimits(MaxResultRows: 2)).Prepare("numbers", new QueryPage(0, 3)));
        }

        [PostgresFact]
        public async Task TestPagesOnPostgres()
        {
            var engine = new QueryEngine(TestModel.Model, TestModel.Mapping);
            await using var connection = new NpgsqlConnection(Environment.GetEnvironmentVariable(PostgresTheoryAttribute.Variable));
            await connection.OpenAsync();
            await PostgresDifferentialTests.CreateTablesAsync(connection);

            var all = Rows(await engine.RunAsync(Sorted, connection));
            var second = await engine.RunAsync(Sorted, connection, page: new QueryPage(3, 3));

            Assert.True(second.IsSuccess, second.Error);
            Assert.Equal(all.Skip(3).Take(3), Rows(second));
            Assert.True(second.HasMore);
        }
    }
}
