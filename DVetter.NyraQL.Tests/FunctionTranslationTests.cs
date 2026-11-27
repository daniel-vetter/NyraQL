namespace DVetter.NyraQL.Tests
{
    public class FunctionTranslationTests
    {
        private static readonly FunctionDefinition Half = new()
        {
            Name = "half",
            Parameters = [new ParameterDefinition("value", DataType.Decimal)],
            ReturnType = DataType.Decimal,
            Implementation = FunctionImplementation.Sync(i => i.Get<decimal?>("value") / 2),
        };

        private static readonly FunctionDefinition Shout = new()
        {
            Name = "shout",
            Parameters = [
                new ParameterDefinition("text", DataType.String),
                new ParameterDefinition("suffix", DataType.String, IsRequired: false),
            ],
            ReturnType = DataType.String,
            Implementation = FunctionImplementation.Sync(i => i.Get<string>("text") + (i.Get<string>("suffix") ?? "!")),
        };

        private static QueryEngineBuilder Configure() => QueryEngine.Create(SqlDialect.Sqlite)
            .AddTable(new SqlTableSource
            {
                Name = "transactions",
                Sql = "SELECT * FROM tbl_buchungen",
                Columns =
                [
                    new SqlColumn { Name = "amount", Type = DataType.Decimal, SqlName = "betrag" },
                    new SqlColumn { Name = "purpose", Type = DataType.String, SqlName = "zweck" },
                    new SqlColumn { Name = "bookedAt", Type = DataType.DateTime, SqlName = "gebucht_am" },
                ],
            });

        private static async Task<string> RunAsync(QueryEngine engine, string code)
        {
            await using var connection = await SqliteTestDatabase.CreateAsync();
            var result = await engine.RunAsync(code, connection);
            Assert.True(result.IsSuccess, result.Error);
            return ResultWriter.Write(result.Value);
        }

        [Fact]
        public async Task TestTemplateRunsInSql()
        {
            const string code = "transactions | where half(amount) > 100 | summarize n = count(), total = sum(value: half(amount))";
            var withSql = Configure().AddFunction(Half with { Sql = "({value} / 2)" }).Build();
            var withoutSql = Configure().AddFunction(Half).Build();

            Assert.Empty(withSql.Prepare(code).Plan!.InMemoryStages);
            Assert.Contains("(\"amount\" / 2)", withSql.Prepare(code).Sql!.Sql);
            Assert.NotEmpty(withoutSql.Prepare(code).Plan!.InMemoryStages);
            Assert.Equal(await RunAsync(withoutSql, code), await RunAsync(withSql, code));
        }

        [Fact]
        public async Task TestCodeTranslationHandlesOptionalArguments()
        {
            const string code = "transactions | where purpose == \"abo\" | project a = shout(text: purpose), b = shout(text: purpose, suffix: \"?\")";
            var engine = Configure().AddFunction(Shout with { Sql = SqlTranslation.Code(c => $"({c["text"]} || {c.Or("suffix", "'!'")})") }).Build();

            Assert.Empty(engine.Prepare(code).Plan!.InMemoryStages);
            Assert.Equal("a | b\n\"abo!\" | \"abo?\"", await RunAsync(engine, code));
        }

        [Fact]
        public void TestReplacedBuiltinUsesNewSql()
        {
            var engine = Configure().ReplaceFunction(BuiltinFunctions.ToUpper with { Sql = "upper({text})" }).Build();
            var query = engine.Prepare("transactions | project p = toupper(purpose)");

            Assert.Empty(query.Plan!.InMemoryStages);
            Assert.Contains("upper(\"purpose\")", query.Sql!.Sql);
            Assert.NotEmpty(Configure().Build().Prepare("transactions | project p = toupper(purpose)").Plan!.InMemoryStages);
        }

        [Fact]
        public void TestReplacedBuiltinWithoutSqlRunsInMemory()
        {
            var engine = Configure().ReplaceFunction(BuiltinFunctions.Trim).Build();
            Assert.Contains(engine.Prepare("transactions | project p = trim(purpose)").Plan!.InMemoryStages, s => s is ProjectStage);
        }

        [Fact]
        public async Task TestReplacedBuiltinUsesNewImplementation()
        {
            var engine = Configure().ReplaceFunction(BuiltinFunctions.Strlen with { Implementation = FunctionImplementation.Sync(_ => 42L) }).Build();
            Assert.Equal("n\n42", await RunAsync(engine, "transactions | take 1 | project n = strlen(purpose)"));
        }

        [Fact]
        public void TestRejectsInvalidDefinitions()
        {
            Assert.Throws<ArgumentException>(() => Configure().ReplaceFunction(BuiltinFunctions.Sum).Build());
            Assert.Throws<ArgumentException>(() => Configure().ReplaceFunction(Half).Build());
            Assert.Throws<ArgumentException>(() => Configure().AddFunction(BuiltinFunctions.Strlen with { Description = "x" }).Build());
            Assert.Throws<ArgumentException>(() => Configure().AddFunction(Half with { Sql = "({amount} / 2)" }));
            Assert.Throws<ArgumentException>(() => Configure().AddFunction(Shout with { Sql = "({text} || {suffix})" }));
            Assert.Throws<ArgumentException>(() => Configure().AddFunction(Half).AddFunction(Half));
        }
    }
}
