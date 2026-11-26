using Microsoft.Data.Sqlite;

namespace MyKusto.Tests
{
    public class TenantIsolationTests
    {
        private static readonly SqlMapping Mapping = new(
        [
            new TableMapping("transactions",
                Columns:
                [
                    new ColumnMapping("amount", "betrag"),
                    new ColumnMapping("purpose", "zweck"),
                    new ColumnMapping("bookedAt", "gebucht_am"),
                ],
                Sql: """
                     SELECT b.betrag, b.zweck, b.gebucht_am
                     FROM tbl_buchungen b
                     JOIN konten k ON k.id = b.konto_id
                     WHERE k.mandant_id = {tenant} AND k.geloescht = 0
                     """),
            new TableMapping("users", "benutzer", [new ColumnMapping("name", "name")], IsGlobal: true),
            new TableMapping("categories", "kategorien",
            [
                new ColumnMapping("purpose", "zweck"),
                new ColumnMapping("category", "kategorie"),
                new ColumnMapping("budget", "budget"),
            ], IsGlobal: true),
        ]);
        private static readonly QueryEngine Sqlite = new(TestModel.Model, Mapping, dialect: SqlDialect.Sqlite);

        [Theory]
        [InlineData(1, 3, 1300.0)]
        [InlineData(2, 1, 50.0)]
        [InlineData(3, 0, null)]
        public async Task TestEachTenantSeesOnlyItsRows(int tenant, long count, double? total)
        {
            var rows = await RunAsync("transactions | summarize n = count(), total = sum(value: amount)", tenant);
            Assert.Equal(count, rows[0][0]);
            Assert.Equal(total, rows[0][1] is decimal value ? (double)value : null);
        }

        [Fact]
        public async Task TestJoinsFilterBothSides()
        {
            var rows = await RunAsync("transactions | join (transactions | project purpose, other = amount) on purpose | project purpose, amount, other", 2);
            Assert.Equal([["Kino", 50m, 50m]], rows.Select(r => r.ToArray()).ToList());
        }

        [Fact]
        public async Task TestSubqueriesOfTheEngineAreFiltered()
        {
            var rows = await RunAsync("transactions | extend score = fuzzy(text: purpose) | join (transactions | project purpose) on purpose | project purpose | sort by purpose", 2);
            Assert.Equal([["Kino"]], rows.Select(r => r.ToArray()).ToList());
        }

        [Fact]
        public async Task TestGlobalTablesAreNotFiltered()
        {
            var rows = await RunAsync("transactions | join categories on purpose | project purpose, category", 2);
            Assert.Equal([["Kino", "Freizeit"]], rows.Select(r => r.ToArray()).ToList());
        }

        [Fact]
        public async Task TestMissingContextIsAnError()
        {
            await using var connection = await CreateDatabaseAsync();
            var query = Sqlite.Prepare("transactions | count");
            await Assert.ThrowsAsync<ArgumentException>(async () => await Sqlite.ExecuteAsync(query, connection));
        }

        [Fact]
        public void TestSqlUsesTheTemplateAsSubquery()
        {
            var query = new QueryEngine(TestModel.Model, Mapping).Prepare("transactions | where amount > @minAmount | project amount");
            Assert.Equal(
                """
                WITH
                s0 AS (SELECT "betrag" AS "amount" FROM (SELECT b.betrag, b.zweck, b.gebucht_am
                FROM tbl_buchungen b
                JOIN konten k ON k.id = b.konto_id
                WHERE k.mandant_id = $1 AND k.geloescht = 0) AS "transactions"),
                s1 AS (SELECT * FROM s0 WHERE ("amount" > $2)),
                s2 AS (SELECT "amount" AS "amount" FROM s1)
                SELECT * FROM s2
                """.Replace("\r\n", "\n"),
                query.Sql!.Sql);
            Assert.Equal(["{tenant}", "@minAmount"], query.Sql.Parameters.Select(p => p!.ToString()!).ToList());
        }

        [Fact]
        public void TestValidateRequiresContextOrGlobal()
        {
            var mapping = new SqlMapping(
            [
                new TableMapping("transactions", "tbl_buchungen", [new ColumnMapping("amount", "betrag"), new ColumnMapping("purpose", "zweck"), new ColumnMapping("bookedAt", "gebucht_am")]),
                new TableMapping("users", "benutzer", [new ColumnMapping("name", "name")], IsGlobal: true),
                new TableMapping("categories", [new ColumnMapping("purpose", "zweck"), new ColumnMapping("category", "kategorie"), new ColumnMapping("budget", "budget")],
                    Sql: "SELECT * FROM kategorien"),
            ]);
            Assert.Empty(mapping.Validate(TestModel.Model));
            Assert.Equal(
            [
                "Table 'transactions' uses no context value such as {tenant}; mark it with IsGlobal if all users may see all rows",
                "Table 'categories' uses no context value such as {tenant}; mark it with IsGlobal if all users may see all rows",
            ], mapping.Validate(TestModel.Model, requireContext: true));
            Assert.Empty(Mapping.Validate(TestModel.Model, requireContext: true));
        }

        [Theory]
        [InlineData("SELECT * FROM t WHERE x = {tenant", "Invalid placeholder")]
        [InlineData("SELECT * FROM t WHERE x = {1a}", "Invalid placeholder")]
        [InlineData("SELECT '}' FROM t", "Unexpected '}'")]
        public void TestInvalidTemplatesAreRejected(string sql, string message)
        {
            var exception = Assert.Throws<FormatException>(() => new SqlMapping([new TableMapping("t", [], sql)]));
            Assert.StartsWith(message, exception.Message);
        }

        [Fact]
        public void TestBracesCanBeEscaped()
        {
            Assert.Equal("SELECT '{\"a\": 1}', $1", SqlTemplate.Render("SELECT '{{\"a\": 1}}', {tenant}", _ => "$1"));
        }

        private static async Task<List<IReadOnlyList<object?>>> RunAsync(string code, int tenant)
        {
            await using var connection = await CreateDatabaseAsync();
            var query = Sqlite.Prepare(code);
            Assert.True(query.CanExecute, query.Error);
            var result = await TableStream.MaterializeAsync(await Sqlite.ExecuteAsync(query, connection, TestModel.ParameterValues, new Dictionary<string, object?> { ["tenant"] = tenant }));
            return ((TableData)result!).Rows.ToList();
        }

        [PostgresFact]
        public async Task TestPostgresSeparatesTenants()
        {
            var postgres = new QueryEngine(TestModel.Model, Mapping);
            await using var connection = new Npgsql.NpgsqlConnection(Environment.GetEnvironmentVariable(PostgresTheoryAttribute.Variable));
            await connection.OpenAsync();
            await using (var command = connection.CreateCommand())
            {
                command.CommandText = Setup("CREATE TEMP TABLE", "NUMERIC", "TIMESTAMP");
                await command.ExecuteNonQueryAsync();
            }

            foreach (var (tenant, days, total) in new[] { (1, 3L, 1400m), (2, 1L, 50m) })
            {
                var query = postgres.Prepare("transactions | join (transactions | project purpose, other = amount) on purpose | summarize n = dcount(value: bookedAt), total = sum(value: amount)");
                var result = (TableData)(await TableStream.MaterializeAsync(await postgres.ExecuteAsync(query, connection, context: new Dictionary<string, object?> { ["tenant"] = tenant })))!;
                Assert.Equal(days, result.Rows[0][0]);
                Assert.Equal(total, result.Rows[0][1]);
            }
        }

        private static string Setup(string create, string decimalType, string dateType) => $"""
            {create} konten (id INTEGER, mandant_id INTEGER, geloescht INTEGER);
            INSERT INTO konten VALUES (10, 1, 0), (11, 1, 0), (12, 1, 1), (20, 2, 0);
            {create} tbl_buchungen (betrag {decimalType}, zweck TEXT, gebucht_am {dateType}, konto_id INTEGER);
            INSERT INTO tbl_buchungen VALUES
                (1200, 'Miete Januar', '2026-01-03 00:00:00', 10),
                (54.9, 'Supermarkt', '2026-01-05 00:00:00', 11),
                (45.1, 'Supermarkt', '2026-01-06 00:00:00', 11),
                (999, 'Gelöscht', '2026-01-07 00:00:00', 12),
                (50, 'Kino', '2026-01-08 00:00:00', 20);
            {create} benutzer (name TEXT);
            {create} kategorien (zweck TEXT, kategorie TEXT, budget INTEGER);
            INSERT INTO kategorien VALUES ('Kino', 'Freizeit', 30), ('Miete Januar', 'Wohnen', 1500);
            """;

        private static async Task<SqliteConnection> CreateDatabaseAsync()
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = Setup("CREATE TABLE", "REAL", "TEXT");
            await command.ExecuteNonQueryAsync();
            return connection;
        }
    }
}
