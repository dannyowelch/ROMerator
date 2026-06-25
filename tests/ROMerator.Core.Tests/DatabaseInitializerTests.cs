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

            using (var connection = new SqliteConnection($"Data Source={databasePath}"))
            {
                connection.Open();

                using var command = connection.CreateCommand();
                command.CommandText = """
                    SELECT COUNT(*) FROM sqlite_master
                    WHERE type = 'table' AND name IN ('platforms', 'collections', 'collection_platform_folders');
                    """;
                var tableCount = Convert.ToInt32(command.ExecuteScalar());

                Assert.Equal(3, tableCount);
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

    [Fact]
    public void Initialize_recreates_database_when_schema_version_mismatches()
    {
        var databasePath = Path.Combine(Path.GetTempPath(), $"romerator-test-{Guid.NewGuid():N}.db");

        try
        {
            DatabaseInitializer.Initialize(databasePath);

            using (var connection = new SqliteConnection($"Data Source={databasePath}"))
            {
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = """
                    DELETE FROM schema_version;
                    INSERT INTO schema_version (version) VALUES (1);
                    """;
                command.ExecuteNonQuery();
            }

            SqliteConnection.ClearAllPools();
            DatabaseInitializer.Initialize(databasePath);

            using var verifyConnection = new SqliteConnection($"Data Source={databasePath}");
            verifyConnection.Open();
            using var versionCommand = verifyConnection.CreateCommand();
            versionCommand.CommandText = "SELECT MAX(version) FROM schema_version;";
            Assert.Equal(DatabaseInitializer.CurrentSchemaVersion, Convert.ToInt32(versionCommand.ExecuteScalar()));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(databasePath))
            {
                File.Delete(databasePath);
            }
        }
    }
}
