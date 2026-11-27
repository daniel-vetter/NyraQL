using Microsoft.Data.Sqlite;

namespace DVetter.NyraQL.Tests
{
    internal static class SqliteTestDatabase
    {
        public static async Task<SqliteConnection> CreateAsync(string connectionString = "Data Source=:memory:")
        {
            var connection = new SqliteConnection(connectionString);
            await connection.OpenAsync();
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
            return connection;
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
