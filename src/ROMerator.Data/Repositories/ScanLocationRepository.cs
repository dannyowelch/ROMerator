using Microsoft.Data.Sqlite;
using ROMerator.Data.Entities;
using ROMerator.Data.Enums;

namespace ROMerator.Data.Repositories;

public sealed class ScanLocationRepository(SqliteConnectionFactory connectionFactory) : IScanLocationRepository
{
    public IReadOnlyList<ScanLocation> GetByPlatformId(long platformId)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, platform_id, path, description, priority, enabled, tier_hint, created_at
            FROM scan_locations
            WHERE platform_id = $platformId
            ORDER BY priority ASC, path COLLATE NOCASE ASC;
            """;
        command.Parameters.AddWithValue("$platformId", platformId);

        var locations = new List<ScanLocation>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            locations.Add(ReadScanLocation(reader));
        }

        return locations;
    }

    public ScanLocation? GetById(long id)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, platform_id, path, description, priority, enabled, tier_hint, created_at
            FROM scan_locations
            WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", id);

        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadScanLocation(reader) : null;
    }

    public bool PathExistsForPlatform(long platformId, string path, long? excludeId = null)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = excludeId is null
            ? "SELECT COUNT(*) FROM scan_locations WHERE platform_id = $platformId AND path = $path;"
            : """
              SELECT COUNT(*) FROM scan_locations
              WHERE platform_id = $platformId AND path = $path AND id <> $excludeId;
              """;

        command.Parameters.AddWithValue("$platformId", platformId);
        command.Parameters.AddWithValue("$path", path);
        if (excludeId is not null)
        {
            command.Parameters.AddWithValue("$excludeId", excludeId.Value);
        }

        return Convert.ToInt32(command.ExecuteScalar()) > 0;
    }

    public long Insert(ScanLocation scanLocation)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO scan_locations (platform_id, path, description, priority, enabled, tier_hint)
            VALUES ($platformId, $path, $description, $priority, $enabled, $tierHint);
            SELECT last_insert_rowid();
            """;

        AddParameters(command, scanLocation);
        return Convert.ToInt64(command.ExecuteScalar());
    }

    public void Update(ScanLocation scanLocation)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE scan_locations
            SET path = $path,
                description = $description,
                priority = $priority,
                enabled = $enabled,
                tier_hint = $tierHint
            WHERE id = $id;
            """;

        command.Parameters.AddWithValue("$id", scanLocation.Id);
        AddParameters(command, scanLocation);
        command.ExecuteNonQuery();
    }

    public void Delete(long id)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM scan_locations WHERE id = $id;";
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    private static void AddParameters(SqliteCommand command, ScanLocation scanLocation)
    {
        command.Parameters.AddWithValue("$platformId", scanLocation.PlatformId);
        command.Parameters.AddWithValue("$path", scanLocation.Path);
        command.Parameters.AddWithValue("$description", scanLocation.Description);
        command.Parameters.AddWithValue("$priority", scanLocation.Priority);
        command.Parameters.AddWithValue("$enabled", scanLocation.Enabled ? 1 : 0);
        command.Parameters.AddWithValue("$tierHint", ToTierHintValue(scanLocation.TierHint));
    }

    private static ScanLocation ReadScanLocation(SqliteDataReader reader)
    {
        return new ScanLocation
        {
            Id = reader.GetInt64(0),
            PlatformId = reader.GetInt64(1),
            Path = reader.GetString(2),
            Description = reader.GetString(3),
            Priority = reader.GetInt32(4),
            Enabled = reader.GetInt32(5) != 0,
            TierHint = ParseTierHint(reader.GetString(6)),
            CreatedAt = DateTime.Parse(reader.GetString(7))
        };
    }

    internal static string ToTierHintValue(ScanLocationTierHint tierHint) =>
        tierHint switch
        {
            ScanLocationTierHint.CuratedSource => "curated_source",
            _ => "neutral"
        };

    internal static ScanLocationTierHint ParseTierHint(string value) =>
        value switch
        {
            "curated_source" => ScanLocationTierHint.CuratedSource,
            _ => ScanLocationTierHint.Neutral
        };
}
