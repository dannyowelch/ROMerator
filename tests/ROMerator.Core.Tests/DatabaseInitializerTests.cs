using Microsoft.Data.Sqlite;
using ROMerator.Data;

namespace ROMerator.Core.Tests;

public class DatabaseInitializerTests
{
    [Fact]
    public void Initialize_creates_schema_on_empty_database()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"romerator-test-{Guid.NewGuid():N}.db");

        try
        {
            DatabaseInitializer.Initialize(databasePath);

            using (var connection = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={databasePath}"))
            {
                connection.Open();

                using var command = connection.CreateCommand();
                command.CommandText = """
                    SELECT COUNT(*) FROM sqlite_master
                    WHERE type = 'table' AND name = 'platforms';
                    """;
                var tableCount = Convert.ToInt32(command.ExecuteScalar());

                Assert.Equal(1, tableCount);
            }

            SqliteConnection.ClearAllPools();
        }
        finally
        {
            if (File.Exists(databasePath))
            {
                File.Delete(databasePath);
            }
        }
    }
}
