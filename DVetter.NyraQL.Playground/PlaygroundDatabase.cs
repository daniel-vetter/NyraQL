using System.Data.Common;
using System.Globalization;
using DVetter.NyraQL;
using Microsoft.Data.Sqlite;
using Npgsql;

namespace DVetter.NyraQL.Playground
{
    public sealed class PlaygroundDatabase(PostgresContainer postgres) : IAsyncDisposable
    {
        private const string SqliteConnection = "Data Source=nyraql-playground;Mode=Memory;Cache=Shared";
        private readonly Lock _gate = new();
        private Task<DbDataSource>? _postgres;
        private Task<DbDataSource>? _sqlite;
        private SqliteConnection? _keepAlive;

        public async Task<DbConnection> OpenAsync(SqlDialect dialect, CancellationToken cancellationToken)
        {
            var source = await GetSource(dialect).WaitAsync(cancellationToken);
            return await source.OpenConnectionAsync(cancellationToken);
        }

        public async ValueTask DisposeAsync()
        {
            foreach (var source in new[] { _postgres, _sqlite })
            {
                if (source is { IsCompletedSuccessfully: true })
                    await source.Result.DisposeAsync();
            }
            if (_keepAlive != null)
                await _keepAlive.DisposeAsync();
        }

        private Task<DbDataSource> GetSource(SqlDialect dialect)
        {
            lock (_gate)
            {
                if (dialect == SqlDialect.Sqlite)
                    return _sqlite = _sqlite is null or { IsFaulted: true } ? CreateSqliteAsync() : _sqlite;
                return _postgres = _postgres is null or { IsFaulted: true } ? CreatePostgresAsync() : _postgres;
            }
        }

        private async Task<DbDataSource> CreatePostgresAsync()
        {
            var source = NpgsqlDataSource.Create(await postgres.StartAsync());
            await SeedAsync(source, sqlite: false);
            return source;
        }

        private async Task<DbDataSource> CreateSqliteAsync()
        {
            _keepAlive = new SqliteConnection(SqliteConnection);
            await _keepAlive.OpenAsync();
            var source = SqliteFactory.Instance.CreateDataSource(SqliteConnection);
            await SeedAsync(source, sqlite: true);
            return source;
        }

        private static async Task SeedAsync(DbDataSource source, bool sqlite)
        {
            await using var connection = await source.OpenConnectionAsync();
            foreach (var table in PlaygroundModel.SeedTables)
            {
                var columns = table.SqlColumns.Select((name, i) => $"{name} {SqlType(table.Data.Columns[i].Type, sqlite)}");
                await ExecuteAsync(connection, $"DROP TABLE IF EXISTS {table.SqlName}", []);
                await ExecuteAsync(connection, $"CREATE TABLE {table.SqlName} ({string.Join(", ", columns)})", []);

                foreach (var rows in table.Data.Rows.Chunk(500))
                {
                    var width = table.SqlColumns.Count;
                    var placeholders = rows.Select((_, r) => $"({string.Join(", ", Enumerable.Range(r * width, width).Select(i => "@p" + i))})");
                    var values = rows.SelectMany(row => row.Select(value => Store(value, sqlite))).ToList();
                    await ExecuteAsync(connection, $"INSERT INTO {table.SqlName} VALUES {string.Join(", ", placeholders)}", values);
                }
            }
        }

        private static async Task ExecuteAsync(DbConnection connection, string sql, IReadOnlyList<object?> values)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = sql;
            for (var i = 0; i < values.Count; i++)
            {
                var parameter = command.CreateParameter();
                parameter.ParameterName = "@p" + i;
                parameter.Value = values[i] ?? DBNull.Value;
                command.Parameters.Add(parameter);
            }
            await command.ExecuteNonQueryAsync();
        }

        private static string SqlType(ScalarType type, bool sqlite) => type switch
        {
            DecimalType or RealType => sqlite ? "REAL" : "numeric",
            LongType => sqlite ? "INTEGER" : "bigint",
            DateTimeType => sqlite ? "TEXT" : "timestamp",
            _ => "text",
        };

        private static object? Store(object? value, bool sqlite) => (value, sqlite) switch
        {
            (decimal number, true) => (double)number,
            (DateTime date, true) => date.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
            _ => value,
        };
    }
}
