using Microsoft.Data.Sqlite;
using ROMerator.Data.Entities;
using ROMerator.Data.Enums;

namespace ROMerator.Data.Repositories;

public interface ICollectionPlatformFolderRepository
{
    IReadOnlyList<CollectionPlatformFolder> GetByCollectionId(long collectionId);

    IReadOnlyList<CollectionPlatformFolder> GetByPlatformId(long platformId);

    IReadOnlyList<CollectionPlatformFolder> GetEnabledByPlatformId(long platformId);

    CollectionPlatformFolder? GetById(long id);

    bool FolderExistsForCollection(long collectionId, string relativeFolderPath, long? excludeId = null);

    bool PlatformExistsForCollection(long collectionId, long platformId, long? excludeId = null);

    long Insert(CollectionPlatformFolder folder);

    void Update(CollectionPlatformFolder folder);

    void Delete(long id);
}

public sealed class CollectionPlatformFolderRepository(SqliteConnectionFactory connectionFactory)
    : ICollectionPlatformFolderRepository
{
    public IReadOnlyList<CollectionPlatformFolder> GetByCollectionId(long collectionId)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, collection_id, platform_id, relative_folder_path, priority, enabled, tier_hint, created_at
            FROM collection_platform_folders
            WHERE collection_id = $collectionId
            ORDER BY priority ASC, relative_folder_path COLLATE NOCASE ASC;
            """;
        command.Parameters.AddWithValue("$collectionId", collectionId);

        return ReadFolders(command);
    }

    public IReadOnlyList<CollectionPlatformFolder> GetByPlatformId(long platformId)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, collection_id, platform_id, relative_folder_path, priority, enabled, tier_hint, created_at
            FROM collection_platform_folders
            WHERE platform_id = $platformId
            ORDER BY priority ASC, relative_folder_path COLLATE NOCASE ASC;
            """;
        command.Parameters.AddWithValue("$platformId", platformId);

        return ReadFolders(command);
    }

    public IReadOnlyList<CollectionPlatformFolder> GetEnabledByPlatformId(long platformId)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, collection_id, platform_id, relative_folder_path, priority, enabled, tier_hint, created_at
            FROM collection_platform_folders
            WHERE platform_id = $platformId AND enabled = 1
            ORDER BY priority ASC, relative_folder_path COLLATE NOCASE ASC;
            """;
        command.Parameters.AddWithValue("$platformId", platformId);

        return ReadFolders(command);
    }

    public CollectionPlatformFolder? GetById(long id)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, collection_id, platform_id, relative_folder_path, priority, enabled, tier_hint, created_at
            FROM collection_platform_folders
            WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", id);

        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadFolder(reader) : null;
    }

    public bool FolderExistsForCollection(long collectionId, string relativeFolderPath, long? excludeId = null)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = excludeId is null
            ? """
              SELECT COUNT(*) FROM collection_platform_folders
              WHERE collection_id = $collectionId AND relative_folder_path = $relativeFolderPath;
              """
            : """
              SELECT COUNT(*) FROM collection_platform_folders
              WHERE collection_id = $collectionId AND relative_folder_path = $relativeFolderPath AND id <> $excludeId;
              """;

        command.Parameters.AddWithValue("$collectionId", collectionId);
        command.Parameters.AddWithValue("$relativeFolderPath", relativeFolderPath);
        if (excludeId is not null)
        {
            command.Parameters.AddWithValue("$excludeId", excludeId.Value);
        }

        return Convert.ToInt32(command.ExecuteScalar()) > 0;
    }

    public bool PlatformExistsForCollection(long collectionId, long platformId, long? excludeId = null)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = excludeId is null
            ? """
              SELECT COUNT(*) FROM collection_platform_folders
              WHERE collection_id = $collectionId AND platform_id = $platformId;
              """
            : """
              SELECT COUNT(*) FROM collection_platform_folders
              WHERE collection_id = $collectionId AND platform_id = $platformId AND id <> $excludeId;
              """;

        command.Parameters.AddWithValue("$collectionId", collectionId);
        command.Parameters.AddWithValue("$platformId", platformId);
        if (excludeId is not null)
        {
            command.Parameters.AddWithValue("$excludeId", excludeId.Value);
        }

        return Convert.ToInt32(command.ExecuteScalar()) > 0;
    }

    public long Insert(CollectionPlatformFolder folder)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO collection_platform_folders (
                collection_id, platform_id, relative_folder_path, priority, enabled, tier_hint)
            VALUES ($collectionId, $platformId, $relativeFolderPath, $priority, $enabled, $tierHint);
            SELECT last_insert_rowid();
            """;
        AddParameters(command, folder);
        return Convert.ToInt64(command.ExecuteScalar());
    }

    public void Update(CollectionPlatformFolder folder)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE collection_platform_folders
            SET platform_id = $platformId,
                relative_folder_path = $relativeFolderPath,
                priority = $priority,
                enabled = $enabled,
                tier_hint = $tierHint
            WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", folder.Id);
        AddParameters(command, folder);
        command.ExecuteNonQuery();
    }

    public void Delete(long id)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM collection_platform_folders WHERE id = $id;";
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    private static List<CollectionPlatformFolder> ReadFolders(SqliteCommand command)
    {
        var folders = new List<CollectionPlatformFolder>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            folders.Add(ReadFolder(reader));
        }

        return folders;
    }

    private static void AddParameters(SqliteCommand command, CollectionPlatformFolder folder)
    {
        command.Parameters.AddWithValue("$collectionId", folder.CollectionId);
        command.Parameters.AddWithValue("$platformId", folder.PlatformId);
        command.Parameters.AddWithValue("$relativeFolderPath", folder.RelativeFolderPath);
        command.Parameters.AddWithValue("$priority", folder.Priority);
        command.Parameters.AddWithValue("$enabled", folder.Enabled ? 1 : 0);
        command.Parameters.AddWithValue("$tierHint", ToTierHintValue(folder.TierHint));
    }

    private static CollectionPlatformFolder ReadFolder(SqliteDataReader reader)
    {
        return new CollectionPlatformFolder
        {
            Id = reader.GetInt64(0),
            CollectionId = reader.GetInt64(1),
            PlatformId = reader.GetInt64(2),
            RelativeFolderPath = reader.GetString(3),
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
