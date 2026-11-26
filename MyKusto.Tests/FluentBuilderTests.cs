namespace MyKusto.Tests
{
    public class FluentBuilderTests
    {
        private static QueryEngineBuilder Configure() => QueryEngine.Create(SqlDialect.Sqlite)
            .AddTable("transactions", t => t
                .FromTable("tbl_buchungen")
                .Column("amount", DataType.Decimal, sqlName: "betrag")
                .Column("purpose", DataType.String, sqlName: "zweck")
                .Column("bookedAt", DataType.DateTime, sqlName: "gebucht_am"));

        private static async Task<string> RunAsync(QueryEngine engine, string code)
        {
            await using var connection = await SqliteTestDatabase.CreateAsync();
            var result = await engine.RunAsync(code, connection);
            Assert.True(result.IsSuccess, result.Error);
            return ResultWriter.Write(result.Value);
        }

        [Fact]
        public async Task TestBuildsTablesAndFunctions()
        {
            var engine = Configure()
                .AddTable("labels", t => t
                    .Column("purpose", DataType.String)
                    .Column("label", DataType.String)
                    .FromMemory(_ => new TableData(
                        [new ColumnDefinition("purpose", DataType.String), new ColumnDefinition("label", DataType.String)],
                        [["Supermarkt", "Essen"]]).ToStream()))
                .AddFunction("half", f => f
                    .Description("Die Hälfte.")
                    .Parameter("value", DataType.Decimal)
                    .Returns(DataType.Decimal)
                    .Implementation(i => i.Get<decimal?>("value") / 2)
                    .Sql("({value} / 2)"))
                .Build();

            const string code = "transactions | where half(amount) > 20 | join (labels) on purpose | project label, h = half(amount)";
            Assert.Contains("(\"amount\" / 2)", engine.Prepare(code).Sql!.Sql);
            Assert.Equal("label | h\n\"Essen\" | 27.45", await RunAsync(engine, code));
            Assert.Equal("Die Hälfte.", engine.Model.FindFunction("half")!.Description);
        }

        [Fact]
        public async Task TestFromDataTakesTheColumns()
        {
            var data = new TableData([new ColumnDefinition("n", DataType.Long)], [[1L], [2L]]);
            var engine = QueryEngine.Create(SqlDialect.Sqlite).AddTable("numbers", t => t.FromData(data)).Build();
            var result = await engine.RunAsync("numbers | summarize total = sum(value: n)");
            Assert.Equal("total\n3", ResultWriter.Write(result.Value));
        }

        [Fact]
        public async Task TestAsyncImplementation()
        {
            var engine = Configure()
                .AddFunction("slow", f => f
                    .Parameter("text", DataType.String)
                    .Returns(DataType.String)
                    .Implementation(async i =>
                    {
                        await Task.Delay(1, i.CancellationToken);
                        return i.Get<string>("text") + "!";
                    }))
                .Build();
            Assert.Equal("s\n\"abo!\"", await RunAsync(engine, "transactions | where purpose == \"abo\" | project s = slow(purpose)"));
        }

        [Fact]
        public void TestReplaceKeepsSqlUntilTheImplementationChanges()
        {
            const string code = "transactions | project p = trim(purpose)";

            var described = Configure().ReplaceFunction("trim", f => f.Description("Eigene Beschreibung")).Build();
            Assert.Empty(described.Prepare(code).Plan!.InMemoryStages);
            Assert.Equal("Eigene Beschreibung", described.Model.FindFunction("trim")!.Description);

            var reimplemented = Configure().ReplaceFunction("trim", f => f.Implementation(i => i.Get<string>("text")?.Trim())).Build();
            Assert.NotEmpty(reimplemented.Prepare(code).Plan!.InMemoryStages);

            var both = Configure().ReplaceFunction("trim", f => f.Implementation(i => i.Get<string>("text")?.Trim()).Sql("trim({text})")).Build();
            Assert.Contains("trim(\"purpose\")", both.Prepare(code).Sql!.Sql);

            var memory = Configure().ReplaceFunction("trim", f => f.WithoutSql()).Build();
            Assert.NotEmpty(memory.Prepare(code).Plan!.InMemoryStages);
        }

        [Fact]
        public void TestRejectsIncompleteDefinitions()
        {
            Assert.Throws<ArgumentException>(() => QueryEngine.Create(SqlDialect.Sqlite).AddTable("t", t => t.Column("x", DataType.Long)));
            Assert.Throws<ArgumentException>(() => QueryEngine.Create(SqlDialect.Sqlite).AddTable("t", t => t.FromTable("a").FromSql("SELECT 1").Column("x", DataType.Long)));
            Assert.Throws<ArgumentException>(() => QueryEngine.Create(SqlDialect.Sqlite).AddTable("t", t => t.FromTable("a")));
            Assert.Throws<ArgumentException>(() => QueryEngine.Create(SqlDialect.Sqlite).AddTable("t", t => t.Column("x", DataType.Long, sqlName: "y").FromMemory(_ => null!)));
            Assert.Throws<ArgumentException>(() => Configure().AddFunction("f", f => f.Implementation(_ => 1L)));
            Assert.Throws<ArgumentException>(() => Configure().AddFunction("f", f => f.Returns(DataType.Long)));
            Assert.Throws<ArgumentException>(() => Configure().AddFunction("f", f => f.Parameter("x", DataType.Long).Parameter("x", DataType.Long)));
            Assert.Throws<ArgumentException>(() => Configure().ReplaceFunction("nope", f => f.Description("x")));
        }
    }
}
