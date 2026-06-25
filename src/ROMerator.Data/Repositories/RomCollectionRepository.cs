using Microsoft.Data.Sqlite;
using ROMerator.Data.Entities;

namespace ROMerator.Data.Repositories;

public interface IRomCollectionRepository
{
    IReadOnlyList<RomCollection> GetAll();

    RomCollection? GetById(long id);

    long Insert(RomCollection collection);

    void Update(RomCollection collection);

    void Delete(long id);

    void TouchLastScanned(long id);
}

public sealed class RomCollectionRepository(SqliteConnectionFactory connectionFactory) : IRomCollectionRepository
{
    public IReadOnlyList<RomCollection> GetAll()
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, name, root_path, description, enabled, last_scanned_at, created_at, updated_at
            FROM collections
            ORDER BY name COLLATE NOCASE;
            """;

        var collections = new List<RomCollection>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            collections.Add(ReadCollection(reader));
        }

        return collections;
    }

    public RomCollection? GetById(long id)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, name, root_path, description, enabled, last_scanned_at, created_at, updated_at
            FROM collections
            WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", id);

        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadCollection(reader) : null;
    }

    public long Insert(RomCollection collection)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO collections (name, root_path, description, enabled, last_scanned_at)
            VALUES ($name, $rootPath, $description, $enabled, $lastScannedAt);
            SELECT last_insert_rowid();
            """;
        AddParameters(command, collection);
        return Convert.ToInt64(command.ExecuteScalar());
    }

    public void Update(RomCollection collection)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE collections
            SET name = $name,
                root_path = $rootPath,
                description = $description,
                enabled = $enabled,
                updated_at = datetime('now')
            WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", collection.Id);
        AddParameters(command, collection);
        command.ExecuteNonQuery();
    }

    public void Delete(long id)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM collections WHERE id = $id;";
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    public void TouchLastScanned(long id)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE collections
            SET last_scanned_at = datetime('now'), updated_at = datetime('now')
            WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    private static void AddParameters(SqliteCommand command, RomCollection collection)
    {
        command.Parameters.AddWithValue("$name", collection.Name);
        command.Parameters.AddWithValue("$rootPath", collection.RootPath);
        command.Parameters.AddWithValue("$description", collection.Description);
        command.Parameters.AddWithValue("$enabled", collection.Enabled ? 1 : 0);
        command.Parameters.AddWithValue(
            "$lastScannedAt",
            collection.LastScannedAt.HasValue
                ? collection.LastScannedAt.Value.ToString("O")
                : DBNull.Value);
    }

    private static RomCollection ReadCollection(SqliteDataReader reader)
    {
        return new RomCollection
        {
            Id = reader.GetInt64(0),
            Name = reader.GetString(1),
            RootPath = reader.GetString(2),
            Description = reader.GetString(3),
            Enabled = reader.GetInt32(4) != 0,
            LastScannedAt = reader.IsDBNull(5) ? null : DateTime.Parse(reader.GetString(5)),
            CreatedAt = DateTime.Parse(reader.GetString(6)),
            UpdatedAt = DateTime.Parse(reader.GetString(7))
        };
    }
}
