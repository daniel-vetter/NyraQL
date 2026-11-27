namespace DVetter.NyraQL.Tests
{
    public class BuilderOptionTests
    {
        private static readonly TableData Numbers = new([new ColumnDefinition("n", DataType.Long)], [[1L], [2L], [3L]]);

        private static QueryEngineBuilder Configure() => QueryEngine.Create(SqlDialect.Sqlite)
            .AddTable("numbers", t => t.Data(Numbers))
            .AddTable("transactions", t => t
                .Sql("SELECT * FROM tbl_buchungen")
                .Column("amount", DataType.Decimal, sqlName: "betrag")
                .Column("purpose", DataType.String, sqlName: "zweck"));

        private static IEnumerable<SyntaxNode> Descendants(SyntaxNode node) =>
            node.GetChildren().SelectMany(child => (IEnumerable<SyntaxNode>)[child, .. Descendants(child)]);

        [Fact]
        public async Task TestAnalyzerPreventsExecution()
        {
            var engine = Configure()
                .AddAnalyzer(context => Descendants(context.Document).OfType<TakeOperatorNode>().Select(take => new Diagnostic(take, "take is not allowed here")))
                .Build();

            var rejected = await engine.RunAsync("numbers | take 1");
            Assert.False(rejected.IsSuccess);
            Assert.Equal(["take is not allowed here"], rejected.Diagnostics.Select(d => d.Message));
            Assert.Null(rejected.Value);

            var accepted = await engine.RunAsync("numbers | count");
            Assert.True(accepted.IsSuccess, accepted.Error);
        }

        [Fact]
        public async Task TestLimitsApplyToEveryExecution()
        {
            var engine = Configure().WithLimits(new ExecutionLimits(MaxResultRows: 2)).Build();

            var tooMany = await engine.RunAsync("numbers");
            Assert.False(tooMany.IsSuccess);
            Assert.Contains("more than 2 rows", tooMany.Error);

            var fewEnough = await engine.RunAsync("numbers | take 2");
            Assert.Equal("n\n1\n2", ResultWriter.Write(fewEnough.Value));
        }

        [Fact]
        public void TestRejectsDuplicateTable()
        {
            var error = Assert.Throws<ArgumentException>(() => Configure().AddTable(InMemoryTableSource.From("numbers", Numbers)));
            Assert.Contains("Table 'numbers' is already defined", error.Message);
        }

        [Fact]
        public void TestRejectsLocalTimeWithoutTimeZone()
        {
            Assert.Throws<ArgumentException>(() => QueryEngine.Create(SqlDialect.Postgres)
                .AddTable("events", t => t
                    .Sql("SELECT * FROM events")
                    .Column("at", DataType.DateTime, storage: DateTimeStorage.LocalTime))
                .Build());
        }

        [Fact]
        public async Task TestTableFunctionWithDependentTypeAndValidation()
        {
            var engine = Configure()
                .AddFunction("firstRows", f => f
                    .TableInput()
                    .Parameter("count", DataType.Long)
                    .Returns(c => c.InputType)
                    .Validate(c => c.InputColumns is { Count: > 1 } ? "firstRows needs a single column" : null)
                    .Implementation(i => i.Table with { Rows = i.Table.Rows.Take((int)i.Get<long>("count")) }))
                .Build();

            var result = await engine.RunAsync("numbers | firstRows(2) | extend twice = n * 2");
            Assert.True(result.IsSuccess, result.Error);
            Assert.Equal("n | twice\n1 | 2\n2 | 4", ResultWriter.Write(result.Value));

            var invalid = await engine.RunAsync("numbers | extend m = n | firstRows(2)");
            Assert.Equal(["firstRows needs a single column"], invalid.Diagnostics.Select(d => d.Message));
        }

        [Fact]
        public async Task TestSqlTranslationAsCode()
        {
            var engine = Configure()
                .AddFunction("scale", f => f
                    .Parameter("value", DataType.Decimal)
                    .Parameter("factor", DataType.Decimal, isRequired: false)
                    .Returns(DataType.Decimal)
                    .Implementation(i => i.Get<decimal?>("value") * (i.Has("factor") ? i.Get<decimal>("factor") : 2))
                    .Sql(c => $"({c["value"]} * {c.Or("factor", "2")})"))
                .Build();

            const string code = "transactions | where purpose == \"Supermarkt\" | project a = scale(value: amount), b = scale(value: amount, factor: 10)";
            var prepared = engine.Prepare(code);
            Assert.True(prepared.CanExecute, string.Join("; ", prepared.Diagnostics.Select(d => d.Message)));
            var sql = prepared.Sql!.Sql;
            Assert.Contains("(\"amount\" * 2)", sql);
            Assert.Empty(engine.Prepare(code).Plan!.InMemoryStages);

            await using var connection = await SqliteTestDatabase.CreateAsync();
            var result = await engine.RunAsync(code, connection);
            Assert.True(result.IsSuccess, result.Error);
            Assert.Equal("a | b\n109.8 | 549", ResultWriter.Write(result.Value));
        }
    }
}
