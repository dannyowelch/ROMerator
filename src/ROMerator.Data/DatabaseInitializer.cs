using System.Reflection;
using Microsoft.Data.Sqlite;

namespace ROMerator.Data;

public static class DatabaseInitializer
{
    public const int CurrentSchemaVersion = 1;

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
        if (appliedVersion >= CurrentSchemaVersion)
        {
            return;
        }

        var schemaSql = LoadSchemaScript();
        using var schemaCommand = connection.CreateCommand();
        schemaCommand.CommandText = schemaSql;
        schemaCommand.ExecuteNonQuery();

        using var insertVersion = connection.CreateCommand();
        insertVersion.CommandText = """
            INSERT OR REPLACE INTO schema_version (version, applied_at)
            VALUES ($version, datetime('now'));
            """;
        insertVersion.Parameters.AddWithValue("$version", CurrentSchemaVersion);
        insertVersion.ExecuteNonQuery();
    }

    private static int GetAppliedVersion(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COALESCE(MAX(version), 0) FROM schema_version;";
        var result = command.ExecuteScalar();
        return Convert.ToInt32(result);
    }

    private static string LoadSchemaScript()
    {
        var assembly = Assembly.GetExecutingAssembly();
        const string resourceName = "ROMerator.Data.Schema.initial.sql";

        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded resource not found: {resourceName}");

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
