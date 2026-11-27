using Microsoft.Data.Sqlite;

namespace DVetter.NyraQL.Sample
{
    public static class SampleDatabase
    {
        public static async Task<SqliteConnection> CreateAsync()
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            await using var setup = connection.CreateCommand();
            setup.CommandText = """
                CREATE TABLE buchungen (betrag REAL, zweck TEXT, gebucht_am TEXT, mandant INTEGER);
                INSERT INTO buchungen VALUES
                    (1200.00, 'Miete', '2026-01-03 00:00:00', 1),
                    (54.90, 'Supermarkt', '2026-01-05 00:00:00', 1),
                    (9.99, 'Streaming', '2026-01-10 00:00:00', 1),
                    (1200.00, 'Miete', '2026-02-03 00:00:00', 1),
                    (73.10, 'Supermarkt', '2026-02-07 00:00:00', 1),
                    (500.00, 'Miete', '2026-01-03 00:00:00', 2);
                """;
            await setup.ExecuteNonQueryAsync();
            return connection;
        }
    }
}
