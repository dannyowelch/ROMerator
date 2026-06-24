using Microsoft.Data.Sqlite;

namespace ROMerator.Data;

public sealed class SqliteConnectionFactory(string databasePath)
{
    private readonly string _connectionString = $"Data Source={databasePath}";

    public SqliteConnection CreateConnection() => new(_connectionString);
}
