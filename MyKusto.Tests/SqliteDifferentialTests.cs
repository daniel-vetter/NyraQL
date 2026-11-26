using Microsoft.Data.Sqlite;

namespace MyKusto.Tests
{
    public class SqliteDifferentialTests
    {
        private static readonly QueryEngine Engine = new(TestModel.Model, TestModel.Mapping, dialect: SqlDialect.Sqlite);

        public static IEnumerable<object[]> Cases() => DataDrivenTest.Cases("ExecutionTests");

        [Theory]
        [MemberData(nameof(Cases))]
        public async Task SqlMatchesInMemory(string name)
        {
            var query = Engine.Prepare(DataDrivenTest.ReadCode("ExecutionTests", name));
            Assert.True(query.CanExecute, query.Error);

            await using var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            await CreateTablesAsync(connection);
            await DifferentialTest.AssertSameAsync(Engine, query, connection, GetStoredData);
        }

        private static TableStream GetStoredData(TableDefinition table)
        {
            var data = TestModel.Data[table.Name];
            var rows = data.Rows
                .Select(row => (IReadOnlyList<object?>)row.Select((value, i) => SqlReader.Normalize(SqlDialect.Sqlite.ConvertValue(value), data.Columns[i].Type)).ToArray())
                .ToList();
            return new TableData(data.Columns, rows).ToStream();
        }

        [Fact]
        public async Task TestDivisionByZeroIsAnError()
        {
            var query = Engine.Prepare("transactions | extend x = amount / 0");
            await using var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            await CreateTablesAsync(connection);
            await Assert.ThrowsAsync<SqliteException>(async () => await TableStream.MaterializeAsync(await Engine.ExecuteAsync(query, connection)));
        }

        private static async Task CreateTablesAsync(SqliteConnection connection)
        {
            await using (var create = connection.CreateCommand())
            {
                create.CommandText =
                    "CREATE TABLE tbl_buchungen (betrag REAL, zweck TEXT, gebucht_am TEXT);" +
                    "CREATE TABLE benutzer (name TEXT);" +
                    "CREATE TABLE kategorien (zweck TEXT, kategorie TEXT, budget INTEGER);";
                await create.ExecuteNonQueryAsync();
            }

            await InsertAsync(connection, "tbl_buchungen", TestModel.Data["transactions"]);
            await InsertAsync(connection, "benutzer", TestModel.Data["users"]);
            await InsertAsync(connection, "kategorien", TestModel.Data["categories"]);
        }

        private static async Task InsertAsync(SqliteConnection connection, string table, TableData data)
        {
            foreach (var row in data.Rows)
            {
                await using var insert = connection.CreateCommand();
                insert.CommandText = $"INSERT INTO {table} VALUES ({string.Join(", ", row.Select((_, i) => "$v" + i))})";
                for (var i = 0; i < row.Count; i++)
                    insert.Parameters.AddWithValue("$v" + i, SqlDialect.Sqlite.ConvertValue(row[i]) ?? DBNull.Value);
                await insert.ExecuteNonQueryAsync();
            }
        }
    }
}
