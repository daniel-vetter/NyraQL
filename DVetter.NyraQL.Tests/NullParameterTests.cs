using Npgsql;

namespace DVetter.NyraQL.Tests
{
    public class NullParameterTests
    {
        private const string Query = "transactions | where purpose == @pattern | extend same = purpose == @pattern, other = purpose != @pattern, listed = purpose in (@pattern, \"abo\") | project purpose, same, other, listed";

        private static readonly Dictionary<string, object?> NullPattern = new(TestModel.ParameterValues) { ["pattern"] = null };

        [Fact]
        public async Task TestNullParameterMatchesEmptyValues()
        {
            var engine = new QueryEngine(TestModel.Model, TestModel.Mapping);
            var result = await TableStream.MaterializeAsync(await engine.ExecuteInMemoryAsync(engine.Prepare(Query), TestModel.GetData, NullPattern)) as TableData;
            Assert.Equal("purpose | same | other | listed\nnull | true | false | true", ResultWriter.Write(result));
        }

        [Fact]
        public async Task TestSqliteMatchesInMemory()
        {
            var engine = new QueryEngine(TestModel.Model, TestModel.Mapping, dialect: SqlDialect.Sqlite);
            await using var connection = await SqliteTestDatabase.CreateAsync();
            await DifferentialTest.AssertSameAsync(engine, engine.Prepare(Query), connection, parameters: NullPattern);
        }

        [PostgresFact]
        public async Task TestPostgresMatchesInMemory()
        {
            var engine = new QueryEngine(TestModel.Model, TestModel.Mapping);
            await using var connection = new NpgsqlConnection(Environment.GetEnvironmentVariable(PostgresTheoryAttribute.Variable));
            await connection.OpenAsync();
            await PostgresDifferentialTests.CreateTablesAsync(connection);
            await DifferentialTest.AssertSameAsync(engine, engine.Prepare(Query), connection, parameters: NullPattern);
        }
    }
}
