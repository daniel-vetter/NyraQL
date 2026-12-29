namespace DVetter.NyraQL.Tests
{
    public class UnboundedReadWarningTests
    {
        private static QueryEngine Create(ExecutionLimits? limits = null)
        {
            var builder = QueryEngine.Create(SqlDialect.Sqlite)
                .AddTable("transactions", t => t
                    .Sql("SELECT * FROM tbl_buchungen")
                    .Column("amount", DataType.Decimal, sqlName: "betrag")
                    .Column("purpose", DataType.String, sqlName: "zweck")
                    .Column("bookedAt", DataType.DateTime, sqlName: "gebucht_am"))
                .AddTable("categories", t => t
                    .Sql("SELECT * FROM kategorien")
                    .Column("purpose", DataType.String, sqlName: "zweck")
                    .Column("category", DataType.String, sqlName: "kategorie"))
                .AddTable("rates", t => t
                    .Load(_ => new TableStream([new ColumnDefinition("purpose", DataType.String), new ColumnDefinition("rate", DataType.Long)], RatesAsync()))
                    .Column("purpose", DataType.String)
                    .Column("rate", DataType.Long))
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

        private static async IAsyncEnumerable<IReadOnlyList<object?>> RatesAsync()
        {
            await Task.Yield();
            yield return ["Miete", 1L];
        }

        private static IReadOnlyList<string> Warn(string code, ExecutionLimits? limits = null, QueryPage? page = null)
        {
            var query = Create(limits).Prepare(code, page);
            Assert.True(query.CanExecute, query.Error);
            return query.Warnings.Select(w => $"{Text(query, w)}: {w.Message}").ToList();
        }

        private static string Text(PreparedQuery query, Diagnostic warning)
        {
            var span = query.Context.Index.GetSpan(warning.Node);
            return query.Context.Index.Text.Substring(span.Start, span.Length);
        }

        private static string Message(string step, string table) =>
            $"{step} does not run in the database, so the query continues in memory and reads all rows of '{table}'. Narrow them first with a 'where' or 'take' that the database can run.";

        [Theory]
        [InlineData("transactions | where shout(purpose) == \"MIETE\"")]
        [InlineData("transactions | extend loud = shout(purpose) | where loud == \"MIETE\"")]
        [InlineData("transactions | sort by shout(purpose) asc")]
        [InlineData("transactions | summarize total = sum(amount) by loud = shout(purpose)")]
        [InlineData("transactions | where shout(purpose) == \"MIETE\" | take 5")]
        [InlineData("transactions | project purpose | where shout(purpose) == \"MIETE\"")]
        [InlineData("let loud = transactions | extend l = shout(purpose); loud | where l == \"MIETE\"")]
        public void TestWarnsAtTheFunctionThatLeavesTheDatabase(string code)
        {
            Assert.Equal([$"shout: {Message("'shout'", "transactions")}"], Warn(code));
        }

        [Theory]
        [InlineData("transactions")]
        [InlineData("transactions | count")]
        [InlineData("transactions | summarize total = sum(amount) by purpose")]
        [InlineData("transactions | where amount > 100 | sort by bookedAt asc")]
        [InlineData("transactions | where amount > 100 | where shout(purpose) == \"MIETE\"")]
        [InlineData("transactions | where shout(purpose) == \"MIETE\" | where amount > 100")]
        [InlineData("transactions | where shout(purpose) == \"MIETE\" and amount > 100")]
        [InlineData("transactions | take 50 | extend loud = shout(purpose) | sort by loud asc")]
        [InlineData("transactions | summarize total = sum(amount) by purpose | extend loud = shout(purpose) | sort by loud asc")]
        [InlineData("transactions | extend loud = shout(purpose)")]
        [InlineData("transactions | extend loud = shout(purpose) | take 5")]
        [InlineData("rates | where shout(purpose) == \"MIETE\"")]
        [InlineData("let a = 5; a + 1")]
        public void TestDoesNotWarnWhenTheDatabaseNarrowsOrNothingIsHeld(string code)
        {
            Assert.Empty(Warn(code));
        }

        [Fact]
        public void TestWarnsAboutATableReadIntoAFunction()
        {
            Assert.Equal([$"chart: {Message("'chart'", "transactions")}"], Warn("transactions | chart()"));
            Assert.Empty(Warn("transactions | where amount > 100 | chart()"));
        }

        [Fact]
        public void TestWarnsAboutBothSidesOfAJoinInMemory()
        {
            Assert.Equal(
                [$"join (rates) on purpose: {Message("This join", "transactions")}"],
                Warn("transactions | join (rates) on purpose"));
            Assert.Equal(
                [$"join (categories) on purpose: {Message("This join", "categories")}"],
                Warn("rates | join (categories) on purpose"));
            Assert.Empty(Warn("transactions | join (categories) on purpose"));
            Assert.Empty(Warn("rates | join (categories | where category == \"Wohnen\") on purpose"));
        }

        [Fact]
        public void TestWarnsInsideASubquery()
        {
            Assert.Equal(
                [$"shout: {Message("'shout'", "transactions")}", $"shout: {Message("'shout'", "categories")}"],
                Warn("transactions | where purpose in (categories | where shout(purpose) == \"MIETE\" | project purpose)"));
        }

        [Fact]
        public void TestPageAndResultLimitNarrowOnlyWhatStreams()
        {
            var limits = new ExecutionLimits(MaxResultRows: 100);

            Assert.Empty(Warn("transactions | extend loud = shout(purpose)", limits));
            Assert.Empty(Warn("transactions | extend loud = shout(purpose)", page: new QueryPage(0, 20)));
            Assert.Single(Warn("transactions | where shout(purpose) == \"MIETE\"", limits));
            Assert.Single(Warn("transactions | where shout(purpose) == \"MIETE\"", page: new QueryPage(0, 20)));
        }

        [Fact]
        public async Task TestWarningsDoNotStopTheRun()
        {
            var engine = Create();
            await using var connection = await SqliteTestDatabase.CreateAsync();
            const string code = "transactions | where shout(purpose) == \"SUPERMARKT\" | project purpose";

            var result = await engine.RunAsync(code, connection);

            Assert.True(result.IsSuccess, result.Error);
            Assert.NotEmpty(((TableData)result.Value!).Rows);
            var warning = Assert.Single(result.Warnings);
            Assert.Equal("shout", code.Substring(warning.Start, warning.Length));
            Assert.Equal(result.Warnings, engine.LanguageService.GetWarnings(code));
            Assert.Empty(engine.LanguageService.GetDiagnostics(code));
        }

        [Fact]
        public void TestNoWarningsWhileTheScriptHasErrors()
        {
            var engine = Create();

            Assert.Empty(engine.Prepare("transactions | where shout(missing) == \"A\"").Warnings);
            Assert.Empty(engine.LanguageService.GetWarnings("transactions | where shout(missing) == \"A\""));
        }
    }
}
