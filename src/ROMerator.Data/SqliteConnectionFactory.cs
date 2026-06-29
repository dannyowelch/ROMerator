using Microsoft.Data.Sqlite;

namespace ROMerator.Data;

public sealed class SqliteConnectionFactory(string databasePath)
{
    private readonly string _connectionString = $"Data Source={databasePath};Default Timeout=30";

    public SqliteConnection CreateConnection() => new ConfiguredSqliteConnection(_connectionString);

    private sealed class ConfiguredSqliteConnection : SqliteConnection
    {
        private bool _configured;

        public ConfiguredSqliteConnection(string connectionString)
            : base(connectionString)
        {
        }

        public override void Open()
        {
            base.Open();
            if (_configured)
            {
                return;
            }

            using var command = CreateCommand();
            command.CommandText = """
                PRAGMA journal_mode = WAL;
                PRAGMA synchronous = NORMAL;
                PRAGMA busy_timeout = 30000;
                """;
            command.ExecuteNonQuery();
            _configured = true;
        }
    }
}
