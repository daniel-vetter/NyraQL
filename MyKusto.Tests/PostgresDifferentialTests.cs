using Npgsql;

namespace MyKusto.Tests
{
    public sealed class PostgresTheoryAttribute : TheoryAttribute
    {
        public const string Variable = "MYKUSTO_POSTGRES";

        public PostgresTheoryAttribute()
        {
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(Variable)))
                Skip = $"Set {Variable} to a Postgres connection string";
        }
    }

    public class PostgresDifferentialTests
    {
        public static IEnumerable<object[]> Cases() => DataDrivenTest.Cases("ExecutionTests");

        [PostgresTheory]
        [MemberData(nameof(Cases))]
        public async Task SqlMatchesInMemory(string name)
        {
            var engine = new QueryEngine(TestModel.Model, TestModel.Mapping);
            var query = engine.Prepare(DataDrivenTest.ReadCode("ExecutionTests", name));
            Assert.True(query.CanExecute, query.Error);

            await using var connection = new NpgsqlConnection(Environment.GetEnvironmentVariable(PostgresTheoryAttribute.Variable));
            await connection.OpenAsync();
            await CreateTablesAsync(connection);

            var viaSql = await TableStream.MaterializeAsync(await engine.ExecuteAsync(query, connection, TestModel.ParameterValues));
            var inMemory = await TableStream.MaterializeAsync(await engine.ExecuteInMemoryAsync(query, TestModel.GetData, TestModel.ParameterValues));
            var ordered = query.Plan!.Plan.Stages.LastOrDefault(s => s is SortStage or SummarizeStage or FunctionStage) is SortStage;
            Assert.Equal(Normalize(inMemory, ordered), Normalize(viaSql, ordered));
        }

        private static string Normalize(object? result, bool ordered)
        {
            if (result is not TableData table)
                return ResultWriter.Write(result);
            var rows = ResultWriter.WriteRows(table);
            return string.Join("\n", [ResultWriter.WriteHeader(table), .. ordered ? rows : rows.Order(StringComparer.Ordinal)]);
        }

        private static async Task CreateTablesAsync(NpgsqlConnection connection)
        {
            await using (var create = new NpgsqlCommand(
                "CREATE TEMP TABLE tbl_buchungen (betrag numeric, zweck text, gebucht_am timestamp);" +
                "CREATE TEMP TABLE benutzer (name text);" +
                "CREATE TEMP TABLE kategorien (zweck text, kategorie text, budget bigint);", connection))
            {
                await create.ExecuteNonQueryAsync();
            }

            foreach (var row in TestModel.Data["transactions"].Rows)
            {
                await using var insert = new NpgsqlCommand("INSERT INTO tbl_buchungen VALUES ($1, $2, $3)", connection);
                insert.Parameters.Add(new NpgsqlParameter { Value = row[0] ?? DBNull.Value, NpgsqlDbType = NpgsqlTypes.NpgsqlDbType.Numeric });
                insert.Parameters.Add(new NpgsqlParameter { Value = row[1] ?? DBNull.Value, NpgsqlDbType = NpgsqlTypes.NpgsqlDbType.Text });
                insert.Parameters.Add(new NpgsqlParameter { Value = row[2] ?? DBNull.Value, NpgsqlDbType = NpgsqlTypes.NpgsqlDbType.Timestamp });
                await insert.ExecuteNonQueryAsync();
            }

            foreach (var row in TestModel.Data["users"].Rows)
            {
                await using var insert = new NpgsqlCommand("INSERT INTO benutzer VALUES ($1)", connection);
                insert.Parameters.Add(new NpgsqlParameter { Value = row[0] ?? DBNull.Value });
                await insert.ExecuteNonQueryAsync();
            }

            foreach (var row in TestModel.Data["categories"].Rows)
            {
                await using var insert = new NpgsqlCommand("INSERT INTO kategorien VALUES ($1, $2, $3)", connection);
                insert.Parameters.Add(new NpgsqlParameter { Value = row[0] ?? DBNull.Value, NpgsqlDbType = NpgsqlTypes.NpgsqlDbType.Text });
                insert.Parameters.Add(new NpgsqlParameter { Value = row[1] ?? DBNull.Value, NpgsqlDbType = NpgsqlTypes.NpgsqlDbType.Text });
                insert.Parameters.Add(new NpgsqlParameter { Value = row[2] ?? DBNull.Value, NpgsqlDbType = NpgsqlTypes.NpgsqlDbType.Bigint });
                await insert.ExecuteNonQueryAsync();
            }
        }
    }
}
