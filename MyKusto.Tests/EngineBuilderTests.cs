using System.Data;
using Microsoft.Data.Sqlite;
using Npgsql;

namespace MyKusto.Tests
{
    public class EngineBuilderTests
    {
        private static readonly IReadOnlyList<ColumnDefinition> LabelColumns =
        [
            new ColumnDefinition("purpose", DataType.String),
            new ColumnDefinition("label", DataType.String),
            new ColumnDefinition("tenant", DataType.Long),
        ];

        private static readonly TableData Labels = new(LabelColumns,
        [
            ["Miete Januar", "Wohnen", 1L],
            ["Supermarkt", "Essen", 1L],
            ["abo", "Abo", 2L],
        ]);

        private static QueryEngineBuilder Configure(SqlDialect dialect) => QueryEngine.Create(dialect)
            .AddTable(new SqlTableSource
            {
                Name = "transactions",
                Table = "tbl_buchungen",
                Columns =
                [
                    new SqlColumn { Name = "amount", Type = DataType.Decimal, SqlName = "betrag" },
                    new SqlColumn { Name = "purpose", Type = DataType.String, SqlName = "zweck" },
                    new SqlColumn { Name = "bookedAt", Type = DataType.DateTime, SqlName = "gebucht_am" },
                ],
            })
            .AddTable(new InMemoryTableSource
            {
                Name = "labels",
                Columns = LabelColumns,
                Load = context => Labels.ToStream() with { Rows = Labels.Rows.Where(r => !context.Values.TryGetValue("tenant", out var tenant) || Equals(r[2], tenant)).ToAsyncEnumerable() },
            })
            .AddParameter("minAmount", DataType.Decimal);

        [Fact]
        public async Task TestJoinsDatabaseWithMemoryTable()
        {
            var engine = Configure(SqlDialect.Sqlite).Build();
            await using var connection = await SqliteTestDatabase.CreateAsync();
            var code = "transactions | where amount > @minAmount | join (labels | project purpose, label) on purpose | summarize total = sum(value: amount) by label | sort by label";

            var plan = engine.Prepare(code).Plan!;
            Assert.True(plan.SqlStageCount > 0);
            Assert.Contains(plan.InMemoryStages, s => s is JoinStage);

            var result = await engine.RunAsync(code, connection, new Dictionary<string, object?> { ["minAmount"] = 10m });
            Assert.True(result.IsSuccess, result.Error);
            Assert.Equal("label | total\n\"Essen\" | 54.9\n\"Wohnen\" | 2400", ResultWriter.Write(result.Value));
        }

        [PostgresFact]
        public async Task TestJoinsPostgresWithMemoryTable()
        {
            await using var connection = new NpgsqlConnection(Environment.GetEnvironmentVariable(PostgresTheoryAttribute.Variable));
            await connection.OpenAsync();
            await PostgresDifferentialTests.CreateTablesAsync(connection);

            var result = await Configure(SqlDialect.Detect(connection)).Build().RunAsync(
                "transactions | join (labels | project purpose, label) on purpose | summarize n = count() by label | sort by label", connection);
            Assert.True(result.IsSuccess, result.Error);
            Assert.Equal("label | n\n\"Abo\" | 1\n\"Essen\" | 1\n\"Wohnen\" | 2", ResultWriter.Write(result.Value));
        }

        [Fact]
        public async Task TestMemoryTablesSeeTheContext()
        {
            var engine = Configure(SqlDialect.Sqlite).Build();
            var result = await engine.RunAsync("labels | project label", context: new Dictionary<string, object?> { ["tenant"] = 2L });
            Assert.Equal("label\n\"Abo\"", ResultWriter.Write(result.Value));
        }

        [Fact]
        public async Task TestOpensAndClosesAClosedConnection()
        {
            var path = Path.Combine(Path.GetTempPath(), $"mykusto-{Guid.NewGuid():N}.db");
            try
            {
                await using (var setup = await SqliteTestDatabase.CreateAsync($"Data Source={path}"))
                {
                }

                await using var connection = new SqliteConnection($"Data Source={path};Pooling=False");
                var result = await Configure(SqlDialect.Sqlite).Build().RunAsync("transactions | count", connection);
                Assert.Equal("count\n8", ResultWriter.Write(result.Value));
                Assert.Equal(ConnectionState.Closed, connection.State);
            }
            finally
            {
                SqliteConnection.ClearAllPools();
                File.Delete(path);
            }
        }

        [Fact]
        public async Task TestUsesTheTransaction()
        {
            await using var connection = await SqliteTestDatabase.CreateAsync();
            await using var transaction = connection.BeginTransaction();
            await using (var insert = connection.CreateCommand())
            {
                insert.Transaction = transaction;
                insert.CommandText = "INSERT INTO tbl_buchungen VALUES (1.5, 'neu', '2026-03-01 00:00:00')";
                await insert.ExecuteNonQueryAsync();
            }

            var result = await Configure(SqlDialect.Sqlite).Build().RunAsync("transactions | where purpose == \"neu\" | count", connection, transaction: transaction);
            Assert.Equal("count\n1", ResultWriter.Write(result.Value));
        }

        [Fact]
        public async Task TestReportsErrorsAsResult()
        {
            var engine = Configure(SqlDialect.Sqlite).Build();

            var syntax = await engine.RunAsync("labels | whre label == 1");
            Assert.False(syntax.IsSuccess);
            Assert.Contains(syntax.Diagnostics, d => d.Start == 9);

            var runtime = await engine.RunAsync("labels | extend x = tenant / 0");
            Assert.False(runtime.IsSuccess);
            Assert.Equal("division by zero", runtime.Error);

            var noConnection = await Assert.ThrowsAsync<InvalidOperationException>(() => engine.RunAsync("transactions | count"));
            Assert.Contains("no connection", noConnection.Message);
        }

        [Fact]
        public void TestRequireContextRejectsTablesWithoutTenant()
        {
            var error = Assert.Throws<ArgumentException>(() => Configure(SqlDialect.Sqlite).RequireContext().Build());
            Assert.Contains("transactions", error.Message);

            QueryEngine.Create(SqlDialect.Sqlite)
                .AddTable(new SqlTableSource { Name = "transactions", Sql = "SELECT * FROM tbl_buchungen WHERE mandant = {tenant}", Columns = [new SqlColumn { Name = "amount", Type = DataType.Decimal }] })
                .AddTable(new SqlTableSource { Name = "users", Table = "benutzer", Columns = [new SqlColumn { Name = "name", Type = DataType.String }], IsGlobal = true })
                .RequireContext()
                .Build();
        }

        [Fact]
        public void TestRejectsInvalidSqlSource()
        {
            Assert.Throws<ArgumentException>(() => QueryEngine.Create(SqlDialect.Sqlite)
                .AddTable(new SqlTableSource { Name = "both", Table = "t", Sql = "SELECT 1", Columns = [new SqlColumn { Name = "x", Type = DataType.Long }] }));
            Assert.Throws<ArgumentException>(() => QueryEngine.Create(SqlDialect.Sqlite)
                .AddTable(new SqlTableSource { Name = "neither", Columns = [new SqlColumn { Name = "x", Type = DataType.Long }] }));
        }

        [Fact]
        public void TestBuiltEngineDoesNotChange()
        {
            var builder = Configure(SqlDialect.Sqlite);
            var engine = builder.Build();
            builder.AddTable(InMemoryTableSource.From("later", Labels));

            Assert.Null(engine.Model.FindTable("later"));
            Assert.NotNull(builder.Build().Model.FindTable("later"));
        }

        [Fact]
        public void TestDetectsTheDialect()
        {
            Assert.Same(SqlDialect.Sqlite, SqlDialect.Detect(new SqliteConnection()));
            Assert.Same(SqlDialect.Postgres, SqlDialect.Detect(new NpgsqlConnection()));
        }

        [Fact]
        public async Task TestRunsInParallel()
        {
            var engine = Configure(SqlDialect.Sqlite).Build();
            var results = await Task.WhenAll(Enumerable.Range(0, 50).Select(i => Task.Run(() =>
                engine.RunAsync("labels | summarize n = count()", context: new Dictionary<string, object?> { ["tenant"] = (long)(i % 2 + 1) }))));
            Assert.All(results.Select((r, i) => (r, i)), t => Assert.Equal(t.i % 2 == 0 ? "n\n2" : "n\n1", ResultWriter.Write(t.r.Value)));
        }
    }
}
