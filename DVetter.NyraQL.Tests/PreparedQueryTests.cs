namespace DVetter.NyraQL.Tests
{
    public class PreparedQueryTests
    {
        private static QueryEngine Create(List<string>? loads = null) => QueryEngine.Create(SqlDialect.Sqlite)
            .AddTable("numbers", t => t
                .Load(context =>
                {
                    loads?.Add((string)context.Values["source"]!);
                    return new TableData([new ColumnDefinition("n", DataType.Long)], [[1L], [2L], [3L]]).ToStream();
                })
                .Column("n", DataType.Long))
            .AddTable("transactions", t => t
                .Sql("SELECT * FROM tbl_buchungen")
                .Column("amount", DataType.Decimal, sqlName: "betrag")
                .Column("purpose", DataType.String, sqlName: "zweck"))
            .AddParameter("min", DataType.Long)
            .Build();

        [Fact]
        public async Task TestPreparedQueryRunsRepeatedly()
        {
            var loads = new List<string>();
            var engine = Create(loads);
            var query = engine.Prepare("numbers | where n >= @min | summarize total = sum(n)");
            Assert.True(query.CanExecute, query.Error);

            var first = await engine.RunAsync(query, parameters: new Dictionary<string, object?> { ["min"] = 2L }, context: new Dictionary<string, object?> { ["source"] = "a" });
            var second = await engine.RunAsync(query, parameters: new Dictionary<string, object?> { ["min"] = 3L }, context: new Dictionary<string, object?> { ["source"] = "b" });

            Assert.Equal("total\n5", ResultWriter.Write(first.Value));
            Assert.Equal("total\n3", ResultWriter.Write(second.Value));
            Assert.Equal(["a", "b"], loads);
        }

        [Fact]
        public async Task TestPreparedQueryMatchesRunningTheCode()
        {
            var engine = Create();
            const string code = "transactions | where amount > 1000 | summarize n = count() by purpose | sort by purpose asc";
            await using var connection = await SqliteTestDatabase.CreateAsync();

            var direct = await engine.RunAsync(code, connection);
            var prepared = await engine.RunAsync(engine.Prepare(code), connection);

            Assert.True(direct.IsSuccess, direct.Error);
            Assert.Equal(ResultWriter.Write(direct.Value), ResultWriter.Write(prepared.Value));
        }

        [Fact]
        public async Task TestInvalidPreparedQueryIsNotRun()
        {
            var loads = new List<string>();
            var engine = Create(loads);
            var query = engine.Prepare("numbers | where missing > 1");
            Assert.False(query.CanExecute);

            var result = await engine.RunAsync(query, context: new Dictionary<string, object?> { ["source"] = "a" });

            Assert.False(result.IsSuccess);
            Assert.Null(result.Value);
            Assert.NotEmpty(result.Diagnostics);
            Assert.Empty(loads);
        }

        [Fact]
        public async Task TestRuntimeErrorOfPreparedQueryIsReportedInTheResult()
        {
            var engine = Create();
            var result = await engine.RunAsync(engine.Prepare("numbers | project x = 10 / (n - 2)"), context: new Dictionary<string, object?> { ["source"] = "a" });

            Assert.False(result.IsSuccess);
            Assert.Contains("ivision by zero", result.Error);
        }
    }
}
