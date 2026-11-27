using Microsoft.Data.Sqlite;
using Npgsql;

namespace DVetter.NyraQL.Tests
{
    public class TimeZoneTests
    {
        private static readonly LanguageModel Model = new(
            tables:
            [
                new TableDefinition("events",
                [
                    new ColumnDefinition("name", DataType.String),
                    new ColumnDefinition("at", DataType.DateTime),
                    new ColumnDefinition("local", DataType.DateTime),
                ]),
            ],
            functions: []);
        private static readonly SqlMapping PostgresMapping = new(
        [
            new TableMapping("events", "ereignisse",
            [
                new ColumnMapping("name", "name"),
                new ColumnMapping("at", "zeitpunkt", DateTimeStorage.WithTimeZone),
                new ColumnMapping("local", "ortszeit", DateTimeStorage.LocalTime, "Europe/Berlin"),
            ]),
        ]);
        private static readonly SqlMapping SqliteMapping = new(
        [
            new TableMapping("events", "ereignisse",
            [
                new ColumnMapping("name", "name"),
                new ColumnMapping("at", "zeitpunkt", DateTimeStorage.WithTimeZone),
                new ColumnMapping("local", "ortszeit"),
            ]),
        ]);
        private const string Query = "events | where at < datetime(2026-07-01 10:30) and local < datetime(2026-07-01 10:30) | project name, at, local | sort by name";

        [Fact]
        public void TestLocalTimeNeedsTimeZone()
        {
            Assert.Throws<ArgumentException>(() => new SqlMapping([new TableMapping("events", "e", [new ColumnMapping("at", "at", DateTimeStorage.LocalTime)])]));
        }

        [Fact]
        public void TestSqliteRejectsLocalTime()
        {
            var mapping = new SqlMapping([new TableMapping("events", "e",
            [
                new ColumnMapping("name", "name"),
                new ColumnMapping("at", "at"),
                new ColumnMapping("local", "local", DateTimeStorage.LocalTime, "Europe/Berlin"),
            ])]);
            var query = new QueryEngine(Model, mapping, dialect: SqlDialect.Sqlite).Prepare("events");
            Assert.False(query.CanExecute);
            Assert.Contains("time zones", query.Error);
        }

        [Fact]
        public async Task TestSqliteConvertsOffsetsToUtc()
        {
            await using var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            await using (var command = connection.CreateCommand())
            {
                command.CommandText = """
                    CREATE TABLE ereignisse (name TEXT, zeitpunkt TEXT, ortszeit TEXT);
                    INSERT INTO ereignisse VALUES
                        ('a', '2026-07-01T12:00:00+02:00', '2026-07-01 10:00:00'),
                        ('b', '2026-07-01T12:00:00+00:00', '2026-07-01 12:00:00');
                    """;
                await command.ExecuteNonQueryAsync();
            }

            Assert.Equal(["a | 2026-07-01 10:00:00 | 2026-07-01 10:00:00"], await RunAsync(new QueryEngine(Model, SqliteMapping, dialect: SqlDialect.Sqlite), connection));
        }

        [PostgresFact]
        public async Task TestPostgresConvertsToUtcWhateverTheSessionTimeZone()
        {
            var connectionString = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable(PostgresTheoryAttribute.Variable)) { Timezone = "Asia/Tokyo" };
            await using var connection = new NpgsqlConnection(connectionString.ConnectionString);
            await connection.OpenAsync();
            await using (var command = new NpgsqlCommand("""
                CREATE TEMP TABLE ereignisse (name text, zeitpunkt timestamptz, ortszeit timestamp);
                INSERT INTO ereignisse VALUES
                    ('a', '2026-07-01 12:00:00+02', '2026-07-01 12:00:00'),
                    ('b', '2026-07-01 12:00:00+00', '2026-07-01 14:00:00');
                """, connection))
            {
                await command.ExecuteNonQueryAsync();
            }

            Assert.Equal(["a | 2026-07-01 10:00:00 | 2026-07-01 10:00:00"], await RunAsync(new QueryEngine(Model, PostgresMapping), connection));
        }

        private static async Task<List<string>> RunAsync(QueryEngine engine, System.Data.Common.DbConnection connection)
        {
            var query = engine.Prepare(Query);
            Assert.True(query.CanExecute, query.Error);
            var result = (TableData)(await TableStream.MaterializeAsync(await engine.ExecuteAsync(query, connection)))!;
            return ResultWriter.WriteRows(result).Select(row => row.Replace("\"", "")).ToList();
        }
    }
}
