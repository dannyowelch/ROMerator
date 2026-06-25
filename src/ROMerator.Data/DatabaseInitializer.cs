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

        var appliedVersion = GetAppliedVersion(connection);
        if (appliedVersion < 1)
        {
            ApplyScript(connection, LoadEmbeddedScript("ROMerator.Data.Schema.initial.sql"));
            SetSchemaVersion(connection, CurrentSchemaVersion);
            return;
        }

        if (appliedVersion < 2)
        {
            ApplyScript(connection, LoadEmbeddedScript("ROMerator.Data.Schema.migration_v2.sql"));
            SetSchemaVersion(connection, 2);
            appliedVersion = 2;
        }

        if (appliedVersion < 3)
        {
            ApplyScript(connection, LoadEmbeddedScript("ROMerator.Data.Schema.migration_v3.sql"));
            SetSchemaVersion(connection, 3);
            appliedVersion = 3;
        }

        if (appliedVersion < 4)
        {
            ApplyScript(connection, LoadEmbeddedScript("ROMerator.Data.Schema.migration_v4.sql"));
            SetSchemaVersion(connection, 4);
            appliedVersion = 4;
        }

        if (appliedVersion < 5)
        {
            ApplyScript(connection, LoadEmbeddedScript("ROMerator.Data.Schema.migration_v5.sql"));
            SetSchemaVersion(connection, 5);
        }
    }

    private static int GetAppliedVersion(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COALESCE(MAX(version), 0) FROM schema_version;";
        var result = command.ExecuteScalar();
        return Convert.ToInt32(result);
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
