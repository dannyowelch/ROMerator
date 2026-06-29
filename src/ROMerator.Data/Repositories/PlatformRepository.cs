using Microsoft.Data.Sqlite;
using ROMerator.Data.Entities;

namespace ROMerator.Data.Repositories;

public sealed class PlatformRepository(SqliteConnectionFactory connectionFactory) : IPlatformRepository
{
    public int Count()
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM platforms;";
        return Convert.ToInt32(command.ExecuteScalar());
    }

    public IReadOnlyList<Platform> GetAll()
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, name, slug, primary_curated_collection_id, primary_archive_collection_id,
                   settings_json, created_at, updated_at
            FROM platforms
            ORDER BY name COLLATE NOCASE;
            """;

        var platforms = new List<Platform>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            platforms.Add(ReadPlatform(reader));
        }

        return platforms;
    }

    public Platform? GetById(long id)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, name, slug, primary_curated_collection_id, primary_archive_collection_id,
                   settings_json, created_at, updated_at
            FROM platforms
            WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", id);

        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadPlatform(reader) : null;
    }

    public bool SlugExists(string slug, long? excludeId = null)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = excludeId is null
            ? "SELECT COUNT(*) FROM platforms WHERE slug = $slug;"
            : "SELECT COUNT(*) FROM platforms WHERE slug = $slug AND id <> $excludeId;";

        command.Parameters.AddWithValue("$slug", slug);
        if (excludeId is not null)
        {
            command.Parameters.AddWithValue("$excludeId", excludeId.Value);
        }

        return Convert.ToInt32(command.ExecuteScalar()) > 0;
    }

    public long Insert(Platform platform)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO platforms (name, slug, primary_curated_collection_id, primary_archive_collection_id, settings_json)
            VALUES ($name, $slug, $curated, $archive, $settings);
            SELECT last_insert_rowid();
            """;

        AddPlatformParameters(command, platform);

        return Convert.ToInt64(command.ExecuteScalar());
    }

    public void Update(Platform platform)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE platforms
            SET name = $name,
                slug = $slug,
                primary_curated_collection_id = $curated,
                primary_archive_collection_id = $archive,
                settings_json = $settings,
                updated_at = datetime('now')
            WHERE id = $id;
            """;

        command.Parameters.AddWithValue("$id", platform.Id);
        AddPlatformParameters(command, platform);
        command.ExecuteNonQuery();
    }

    public void Delete(long id)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM platforms WHERE id = $id;";
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    private static void AddPlatformParameters(SqliteCommand command, Platform platform)
    {
        command.Parameters.AddWithValue("$name", platform.Name);
        command.Parameters.AddWithValue("$slug", platform.Slug);
        command.Parameters.AddWithValue("$curated", (object?)platform.PrimaryCuratedCollectionId ?? DBNull.Value);
        command.Parameters.AddWithValue("$archive", (object?)platform.PrimaryArchiveCollectionId ?? DBNull.Value);
        command.Parameters.AddWithValue("$settings", (object?)platform.SettingsJson ?? DBNull.Value);
    }

    private static Platform ReadPlatform(SqliteDataReader reader)
    {
        return new Platform
        {
            Id = reader.GetInt64(0),
            Name = reader.GetString(1),
            Slug = reader.GetString(2),
            PrimaryCuratedCollectionId = reader.IsDBNull(3) ? null : reader.GetInt64(3),
            PrimaryArchiveCollectionId = reader.IsDBNull(4) ? null : reader.GetInt64(4),
            SettingsJson = reader.IsDBNull(5) ? null : reader.GetString(5),
            CreatedAt = DateTime.Parse(reader.GetString(6)),
            UpdatedAt = DateTime.Parse(reader.GetString(7))
        };
    }
}
