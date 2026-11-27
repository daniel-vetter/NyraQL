using System.ComponentModel;
using System.Diagnostics;
using System.Net.Sockets;
using Npgsql;

namespace DVetter.NyraQL.Playground
{
    public sealed class PostgresContainer(IConfiguration configuration, ILogger<PostgresContainer> logger) : IAsyncDisposable
    {
        private const string Name = "nyraql-playground";
        private const string Image = "postgres:18";
        private const int Port = 55433;
        private static readonly string[] Runtimes = ["wslc", "docker", "podman"];
        private static readonly string LocalConnection = $"Host=127.0.0.1;Port={Port};Username=nyraql;Password=nyraql;Database=nyraql;Timeout=3";
        private string? _runtime;

        public async Task<string> StartAsync()
        {
            if (configuration.GetConnectionString("playground") is { Length: > 0 } configured)
                return configured;
            if (await CanConnectAsync())
                return LocalConnection;

            foreach (var runtime in Runtimes)
            {
                var arguments = $"run -d --rm --name {Name} -p {Port}:5432 -e POSTGRES_USER=nyraql -e POSTGRES_PASSWORD=nyraql -e POSTGRES_DB=nyraql {Image}";
                if (await RunAsync(runtime, arguments) != 0)
                    continue;

                _runtime = runtime;
                logger.LogInformation("Started {Image} as container {Name} with {Runtime}", Image, Name, runtime);
                for (var attempt = 0; attempt < 120; attempt++)
                {
                    if (await CanConnectAsync())
                        return LocalConnection;
                    await Task.Delay(500);
                }
                throw new InvalidOperationException($"The Postgres container '{Name}' was started but does not accept connections");
            }

            throw new InvalidOperationException(
                $"Postgres is not available: none of {string.Join(", ", Runtimes)} could start {Image}. Start a container runtime, set ConnectionStrings:playground, or switch to SQLite.");
        }

        public async ValueTask DisposeAsync()
        {
            if (_runtime != null)
                await RunAsync(_runtime, $"stop {Name}");
        }

        private static async Task<bool> CanConnectAsync()
        {
            try
            {
                await using var connection = new NpgsqlConnection(LocalConnection);
                await connection.OpenAsync();
                return true;
            }
            catch (Exception e) when (e is NpgsqlException or SocketException or TimeoutException or IOException)
            {
                return false;
            }
        }

        private static async Task<int> RunAsync(string fileName, string arguments)
        {
            try
            {
                using var process = Process.Start(new ProcessStartInfo(fileName, arguments)
                {
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                });
                if (process == null)
                    return -1;

                await Task.WhenAll(process.StandardOutput.ReadToEndAsync(), process.StandardError.ReadToEndAsync());
                await process.WaitForExitAsync();
                return process.ExitCode;
            }
            catch (Win32Exception)
            {
                return -1;
            }
        }
    }
}
