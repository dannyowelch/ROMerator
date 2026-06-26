using Microsoft.Data.Sqlite;
using ROMerator.Data.Entities;

namespace ROMerator.Data.Repositories;

public interface ICollectionUnmappedFolderRepository
{
    IReadOnlyList<CollectionUnmappedFolder> GetByCollectionId(long collectionId);

    bool FolderExistsForCollection(long collectionId, string relativeFolderPath);

    long Insert(CollectionUnmappedFolder folder);

    void Delete(long id);

    void DeleteByCollectionAndPath(long collectionId, string relativeFolderPath);
}

public sealed class CollectionUnmappedFolderRepository(SqliteConnectionFactory connectionFactory)
    : ICollectionUnmappedFolderRepository
{
    public IReadOnlyList<CollectionUnmappedFolder> GetByCollectionId(long collectionId)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, collection_id, relative_folder_path, created_at
            FROM collection_unmapped_folders
            WHERE collection_id = $collectionId
            ORDER BY relative_folder_path COLLATE NOCASE ASC;
            """;
        command.Parameters.AddWithValue("$collectionId", collectionId);

        var folders = new List<CollectionUnmappedFolder>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            folders.Add(ReadFolder(reader));
        }

        return folders;
    }

    public bool FolderExistsForCollection(long collectionId, string relativeFolderPath)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT COUNT(*)
            FROM collection_unmapped_folders
            WHERE collection_id = $collectionId
              AND relative_folder_path = $relativeFolderPath;
            """;
        command.Parameters.AddWithValue("$collectionId", collectionId);
        command.Parameters.AddWithValue("$relativeFolderPath", relativeFolderPath);

        return Convert.ToInt32(command.ExecuteScalar()) > 0;
    }

    public long Insert(CollectionUnmappedFolder folder)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO collection_unmapped_folders (collection_id, relative_folder_path)
            VALUES ($collectionId, $relativeFolderPath);
            SELECT last_insert_rowid();
            """;
        command.Parameters.AddWithValue("$collectionId", folder.CollectionId);
        command.Parameters.AddWithValue("$relativeFolderPath", folder.RelativeFolderPath);
        return Convert.ToInt64(command.ExecuteScalar());
    }

    public void Delete(long id)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM collection_unmapped_folders WHERE id = $id;";
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    public void DeleteByCollectionAndPath(long collectionId, string relativeFolderPath)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            DELETE FROM collection_unmapped_folders
            WHERE collection_id = $collectionId
              AND relative_folder_path = $relativeFolderPath;
            """;
        command.Parameters.AddWithValue("$collectionId", collectionId);
        command.Parameters.AddWithValue("$relativeFolderPath", relativeFolderPath);
        command.ExecuteNonQuery();
    }

    private static CollectionUnmappedFolder ReadFolder(SqliteDataReader reader)
    {
        return new CollectionUnmappedFolder
        {
            Id = reader.GetInt64(0),
            CollectionId = reader.GetInt64(1),
            RelativeFolderPath = reader.GetString(2),
            CreatedAt = DateTime.Parse(reader.GetString(3))
        };
    }
}
