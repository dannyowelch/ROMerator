using System.Reflection;
using Microsoft.Data.Sqlite;

namespace ROMerator.Data;

public static class DatabaseInitializer
{
    public const int CurrentSchemaVersion = 5;

    public static void Initialize(string databasePath)
    {
        var directory = Path.GetDirectoryName(databasePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var databaseExists = File.Exists(databasePath);
        var appliedVersion = databaseExists ? GetAppliedVersion(databasePath) : 0;

        if (appliedVersion != CurrentSchemaVersion)
        {
            SqliteConnection.ClearAllPools();

            if (databaseExists)
            {
                File.Delete(databasePath);
            }

            CreateFreshDatabase(databasePath);
            return;
        }
    }

    private static void CreateFreshDatabase(string databasePath)
    {
        using var connection = new SqliteConnection($"Data Source={databasePath}");
        connection.Open();

        using var versionCommand = connection.CreateCommand();
        versionCommand.CommandText = """
            CREATE TABLE IF NOT EXISTS schema_version (
                version     INTEGER NOT NULL PRIMARY KEY,
                applied_at  TEXT NOT NULL DEFAULT (datetime('now'))
            );
            """;
        versionCommand.ExecuteNonQuery();

        ApplyScript(connection, LoadEmbeddedScript("ROMerator.Data.Schema.initial.sql"));
        SetSchemaVersion(connection, CurrentSchemaVersion);
    }

    private static int GetAppliedVersion(string databasePath)
    {
        using var connection = new SqliteConnection($"Data Source={databasePath}");
        connection.Open();

        using var tableCheck = connection.CreateCommand();
        tableCheck.CommandText = """
            SELECT COUNT(*) FROM sqlite_master
            WHERE type = 'table' AND name = 'schema_version';
            """;
        if (Convert.ToInt32(tableCheck.ExecuteScalar()) == 0)
        {
            return 0;
        }

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COALESCE(MAX(version), 0) FROM schema_version;";
        return Convert.ToInt32(command.ExecuteScalar());
    }

    private static void ApplyScript(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private static void SetSchemaVersion(SqliteConnection connection, int version)
    {
        using var insertVersion = connection.CreateCommand();
        insertVersion.CommandText = """
            INSERT OR REPLACE INTO schema_version (version, applied_at)
            VALUES ($version, datetime('now'));
            """;
        insertVersion.Parameters.AddWithValue("$version", version);
        insertVersion.ExecuteNonQuery();
    }

    private static string LoadEmbeddedScript(string resourceName)
    {
        var assembly = Assembly.GetExecutingAssembly();

        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded resource not found: {resourceName}");

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
