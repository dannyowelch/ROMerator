using Microsoft.Data.Sqlite;
using ROMerator.Data.Entities;
using ROMerator.Data.Enums;

namespace ROMerator.Data.Repositories;

public sealed class GameFileRepository(SqliteConnectionFactory connectionFactory) : IGameFileRepository
{
    public GameFile? GetByRelativePath(long collectionId, string relativePath)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, collection_id, platform_id, collection_platform_folder_id, relative_path,
                   filename, extension, size, mtime_utc, sha1, container_type, status, last_scanned_at
            FROM files
            WHERE collection_id = $collectionId AND relative_path = $relativePath;
            """;
        command.Parameters.AddWithValue("$collectionId", collectionId);
        command.Parameters.AddWithValue("$relativePath", relativePath);

        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadGameFile(reader) : null;
    }

    public IReadOnlyList<string> GetActiveRelativePaths(long collectionId, long collectionPlatformFolderId)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT relative_path
            FROM files
            WHERE collection_id = $collectionId
              AND collection_platform_folder_id = $collectionPlatformFolderId
              AND status = 'active';
            """;
        command.Parameters.AddWithValue("$collectionId", collectionId);
        command.Parameters.AddWithValue("$collectionPlatformFolderId", collectionPlatformFolderId);

        var paths = new List<string>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            paths.Add(reader.GetString(0));
        }

        return paths;
    }

    public GameFileUpsertOutcome Upsert(GameFileUpsert file)
    {
        var existing = GetByRelativePath(file.CollectionId, file.RelativePath);
        if (existing is null)
        {
            var fileId = Insert(file);
            return new GameFileUpsertOutcome(GameFileUpsertResult.Inserted, fileId);
        }

        if (IsUnchanged(existing, file))
        {
            TouchLastScanned(existing.Id);
            return new GameFileUpsertOutcome(GameFileUpsertResult.Unchanged, existing.Id);
        }

        Update(existing.Id, file);
        return new GameFileUpsertOutcome(GameFileUpsertResult.Updated, existing.Id);
    }

    public void ReplaceArchiveEntries(long containerFileId, IReadOnlyList<ArchiveEntryUpsert> entries)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();
        using var transaction = connection.BeginTransaction();

        using (var deleteCommand = connection.CreateCommand())
        {
            deleteCommand.Transaction = transaction;
            deleteCommand.CommandText = "DELETE FROM archive_entries WHERE container_file_id = $containerFileId;";
            deleteCommand.Parameters.AddWithValue("$containerFileId", containerFileId);
            deleteCommand.ExecuteNonQuery();
        }

        foreach (var entry in entries)
        {
            using var insertCommand = connection.CreateCommand();
            insertCommand.Transaction = transaction;
            insertCommand.CommandText = """
                INSERT INTO archive_entries (container_file_id, inner_path, size, sha1)
                VALUES ($containerFileId, $innerPath, $size, $sha1);
                """;
            insertCommand.Parameters.AddWithValue("$containerFileId", containerFileId);
            insertCommand.Parameters.AddWithValue("$innerPath", entry.InnerPath);
            insertCommand.Parameters.AddWithValue("$size", entry.Size);
            insertCommand.Parameters.AddWithValue("$sha1", (object?)entry.Sha1 ?? DBNull.Value);
            insertCommand.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    public int MarkMissing(
        long collectionId,
        long collectionPlatformFolderId,
        IReadOnlySet<string> activeRelativePaths)
    {
        var existingPaths = GetActiveRelativePaths(collectionId, collectionPlatformFolderId);
        var missingPaths = existingPaths.Where(path => !activeRelativePaths.Contains(path)).ToList();
        if (missingPaths.Count == 0)
        {
            return 0;
        }

        using var connection = connectionFactory.CreateConnection();
        connection.Open();
        using var transaction = connection.BeginTransaction();

        var marked = 0;
        foreach (var path in missingPaths)
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                UPDATE files
                SET status = 'missing', last_scanned_at = datetime('now')
                WHERE collection_id = $collectionId
                  AND collection_platform_folder_id = $collectionPlatformFolderId
                  AND relative_path = $relativePath;
                """;
            command.Parameters.AddWithValue("$collectionId", collectionId);
            command.Parameters.AddWithValue("$collectionPlatformFolderId", collectionPlatformFolderId);
            command.Parameters.AddWithValue("$relativePath", path);
            marked += command.ExecuteNonQuery();
        }

        transaction.Commit();
        return marked;
    }

    public int RebaseRelativePaths(
        long collectionId,
        long collectionPlatformFolderId,
        string oldRelativeFolderPrefix,
        string newRelativeFolderPrefix)
    {
        var oldPrefix = NormalizeRelativePath(oldRelativeFolderPrefix);
        var newPrefix = NormalizeRelativePath(newRelativeFolderPrefix);
        if (string.Equals(oldPrefix, newPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return 0;
        }

        using var connection = connectionFactory.CreateConnection();
        connection.Open();
        using var transaction = connection.BeginTransaction();

        using var selectCommand = connection.CreateCommand();
        selectCommand.Transaction = transaction;
        selectCommand.CommandText = """
            SELECT id, relative_path
            FROM files
            WHERE collection_id = $collectionId
              AND collection_platform_folder_id = $collectionPlatformFolderId;
            """;
        selectCommand.Parameters.AddWithValue("$collectionId", collectionId);
        selectCommand.Parameters.AddWithValue("$collectionPlatformFolderId", collectionPlatformFolderId);

        var updates = new List<(long FileId, string RelativePath)>();
        using (var reader = selectCommand.ExecuteReader())
        {
            while (reader.Read())
            {
                var fileId = reader.GetInt64(0);
                var relativePath = reader.GetString(1);
                if (!IsUnderRelativePathPrefix(relativePath, oldPrefix))
                {
                    continue;
                }

                updates.Add((fileId, RebaseRelativePathPrefix(relativePath, oldPrefix, newPrefix)));
            }
        }

        var updated = 0;
        foreach (var (fileId, relativePath) in updates)
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                UPDATE files
                SET relative_path = $relativePath,
                    last_scanned_at = datetime('now')
                WHERE id = $id;
                """;
            command.Parameters.AddWithValue("$id", fileId);
            command.Parameters.AddWithValue("$relativePath", relativePath);
            updated += command.ExecuteNonQuery();
        }

        transaction.Commit();
        return updated;
    }

    public int ReassignPlatformForFolder(long collectionPlatformFolderId, long newPlatformId)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE files
            SET platform_id = $newPlatformId,
                last_scanned_at = datetime('now')
            WHERE collection_platform_folder_id = $collectionPlatformFolderId;
            """;
        command.Parameters.AddWithValue("$newPlatformId", newPlatformId);
        command.Parameters.AddWithValue("$collectionPlatformFolderId", collectionPlatformFolderId);
        return command.ExecuteNonQuery();
    }

    public IReadOnlyList<PlatformGameFile> GetByPlatformId(long platformId, bool includeMissing = false) =>
        QueryPlatformGameFiles(
            """
            WHERE f.platform_id = $platformId
            ORDER BY f.filename COLLATE NOCASE;
            """,
            command => command.Parameters.AddWithValue("$platformId", platformId),
            includeMissing);

    public IReadOnlyList<PlatformGameFile> GetByPlatformIdAndCollectionId(
        long platformId,
        long collectionId,
        bool includeMissing = false) =>
        QueryPlatformGameFiles(
            """
            WHERE f.platform_id = $platformId
              AND f.collection_id = $collectionId
            ORDER BY f.filename COLLATE NOCASE;
            """,
            command =>
            {
                command.Parameters.AddWithValue("$platformId", platformId);
                command.Parameters.AddWithValue("$collectionId", collectionId);
            },
            includeMissing);

    public IReadOnlyList<PlatformGameFile> GetByCollectionId(long collectionId, bool includeMissing = false) =>
        QueryPlatformGameFiles(
            """
            WHERE f.collection_id = $collectionId
            ORDER BY f.filename COLLATE NOCASE;
            """,
            command => command.Parameters.AddWithValue("$collectionId", collectionId),
            includeMissing);

    public IReadOnlySet<long> GetPlatformIdsWithGameFiles(bool includeMissing = false)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = includeMissing
            ? "SELECT DISTINCT platform_id FROM files;"
            : "SELECT DISTINCT platform_id FROM files WHERE status = 'active';";

        var platformIds = new HashSet<long>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            platformIds.Add(reader.GetInt64(0));
        }

        return platformIds;
    }

    public IReadOnlyList<ArchiveEntry> GetArchiveEntries(long containerFileId)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, container_file_id, inner_path, size, sha1
            FROM archive_entries
            WHERE container_file_id = $containerFileId
            ORDER BY inner_path COLLATE NOCASE;
            """;
        command.Parameters.AddWithValue("$containerFileId", containerFileId);

        var entries = new List<ArchiveEntry>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            entries.Add(new ArchiveEntry
            {
                Id = reader.GetInt64(0),
                ContainerFileId = reader.GetInt64(1),
                InnerPath = reader.GetString(2),
                Size = reader.GetInt64(3),
                Sha1 = reader.IsDBNull(4) ? null : reader.GetString(4)
            });
        }

        return entries;
    }

    public IReadOnlyDictionary<long, string> GetPrimaryArchiveEntrySha1ByContainerFileIds(
        IReadOnlyList<long> containerFileIds)
    {
        if (containerFileIds.Count == 0)
        {
            return new Dictionary<long, string>();
        }

        var results = new Dictionary<long, string>();
        foreach (var batch in SqliteBatchHelper.Chunk(containerFileIds))
        {
            foreach (var pair in QueryPrimaryArchiveEntrySha1ByContainerFileIds(batch))
            {
                results[pair.Key] = pair.Value;
            }
        }

        return results;
    }

    private Dictionary<long, string> QueryPrimaryArchiveEntrySha1ByContainerFileIds(IReadOnlyList<long> containerFileIds)
    {
        var parameterNames = containerFileIds.Select((_, index) => $"$containerFileId{index}").ToList();

        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT container_file_id, sha1
            FROM (
                SELECT container_file_id, sha1,
                       ROW_NUMBER() OVER (
                           PARTITION BY container_file_id
                           ORDER BY size DESC, inner_path COLLATE NOCASE) AS row_number
                FROM archive_entries
                WHERE sha1 IS NOT NULL
                  AND container_file_id IN ({string.Join(", ", parameterNames)})
            )
            WHERE row_number = 1;
            """;

        for (var index = 0; index < containerFileIds.Count; index++)
        {
            command.Parameters.AddWithValue(parameterNames[index], containerFileIds[index]);
        }

        var results = new Dictionary<long, string>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            results[reader.GetInt64(0)] = reader.GetString(1);
        }

        return results;
    }

    private IReadOnlyList<PlatformGameFile> QueryPlatformGameFiles(
        string whereClause,
        Action<SqliteCommand> configure,
        bool includeMissing)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT f.id, f.collection_id, f.platform_id, f.collection_platform_folder_id, f.relative_path,
                   f.filename, f.extension, f.size, f.mtime_utc, f.sha1, f.container_type, f.status,
                   f.last_scanned_at,
                   c.name,
                   c.root_path,
                   p.name,
                   COALESCE(ae.archive_entry_count, 0) AS archive_entry_count
            FROM files f
            INNER JOIN collections c ON c.id = f.collection_id
            INNER JOIN platforms p ON p.id = f.platform_id
            LEFT JOIN (
                SELECT container_file_id, COUNT(*) AS archive_entry_count
                FROM archive_entries
                GROUP BY container_file_id
            ) ae ON ae.container_file_id = f.id
            {whereClause}
            """;
        configure(command);

        var results = new List<PlatformGameFile>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var file = ReadGameFile(reader);

            if (!includeMissing && file.Status == FileStatus.Missing)
            {
                continue;
            }

            results.Add(new PlatformGameFile
            {
                File = file,
                CollectionName = reader.GetString(13),
                CollectionRootPath = reader.GetString(14),
                PlatformName = reader.GetString(15),
                ArchiveEntryCount = reader.GetInt32(16)
            });
        }

        return results;
    }

    private long Insert(GameFileUpsert file)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO files (
                collection_id, platform_id, collection_platform_folder_id, relative_path,
                filename, extension, size, mtime_utc, sha1, container_type, status, last_scanned_at)
            VALUES (
                $collectionId, $platformId, $collectionPlatformFolderId, $relativePath,
                $filename, $extension, $size, $mtimeUtc, $sha1, $containerType, 'active', datetime('now'));
            SELECT last_insert_rowid();
            """;
        AddUpsertParameters(command, file);
        return Convert.ToInt64(command.ExecuteScalar());
    }

    private void Update(long fileId, GameFileUpsert file)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE files
            SET collection_platform_folder_id = $collectionPlatformFolderId,
                filename = $filename,
                extension = $extension,
                size = $size,
                mtime_utc = $mtimeUtc,
                sha1 = $sha1,
                container_type = $containerType,
                status = 'active',
                last_scanned_at = datetime('now')
            WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", fileId);
        AddUpsertParameters(command, file);
        command.ExecuteNonQuery();
    }

    private void TouchLastScanned(long fileId)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE files
            SET status = 'active', last_scanned_at = datetime('now')
            WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", fileId);
        command.ExecuteNonQuery();
    }

    private static void AddUpsertParameters(SqliteCommand command, GameFileUpsert file)
    {
        command.Parameters.AddWithValue("$collectionId", file.CollectionId);
        command.Parameters.AddWithValue("$platformId", file.PlatformId);
        command.Parameters.AddWithValue("$collectionPlatformFolderId", file.CollectionPlatformFolderId);
        command.Parameters.AddWithValue("$relativePath", file.RelativePath);
        command.Parameters.AddWithValue("$filename", file.Filename);
        command.Parameters.AddWithValue("$extension", (object?)file.Extension ?? DBNull.Value);
        command.Parameters.AddWithValue("$size", file.Size);
        command.Parameters.AddWithValue("$mtimeUtc", file.MtimeUtc.ToString("O"));
        command.Parameters.AddWithValue("$sha1", (object?)file.Sha1 ?? DBNull.Value);
        command.Parameters.AddWithValue("$containerType", ToContainerTypeValue(file.ContainerType));
    }

    private static bool IsUnchanged(GameFile existing, GameFileUpsert file)
    {
        return existing.Size == file.Size
            && existing.MtimeUtc.ToUniversalTime().Ticks == file.MtimeUtc.ToUniversalTime().Ticks
            && existing.ContainerType == file.ContainerType
            && string.Equals(existing.Sha1, file.Sha1, StringComparison.OrdinalIgnoreCase);
    }

    private static GameFile ReadGameFile(SqliteDataReader reader)
    {
        return new GameFile
        {
            Id = reader.GetInt64(0),
            CollectionId = reader.GetInt64(1),
            PlatformId = reader.GetInt64(2),
            CollectionPlatformFolderId = reader.GetInt64(3),
            RelativePath = reader.GetString(4),
            Filename = reader.GetString(5),
            Extension = reader.IsDBNull(6) ? null : reader.GetString(6),
            Size = reader.GetInt64(7),
            MtimeUtc = DateTime.Parse(reader.GetString(8)),
            Sha1 = reader.IsDBNull(9) ? null : reader.GetString(9),
            ContainerType = ParseContainerType(reader.GetString(10)),
            Status = reader.GetString(11) == "missing" ? FileStatus.Missing : FileStatus.Active,
            LastScannedAt = DateTime.Parse(reader.GetString(12))
        };
    }

    internal static string ToContainerTypeValue(ContainerType containerType) =>
        containerType switch
        {
            ContainerType.Zip => "zip",
            ContainerType.SevenZip => "7z",
            _ => "none"
        };

    internal static ContainerType ParseContainerType(string value) =>
        value switch
        {
            "zip" => ContainerType.Zip,
            "7z" => ContainerType.SevenZip,
            _ => ContainerType.None
        };

    private static string NormalizeRelativePath(string relativePath) =>
        relativePath.Replace('\\', '/').TrimStart('/');

    private static string RebaseRelativePathPrefix(string relativePath, string oldPrefix, string newPrefix)
    {
        var normalized = NormalizeRelativePath(relativePath);
        var oldNormalized = NormalizeRelativePath(oldPrefix);
        var newNormalized = NormalizeRelativePath(newPrefix);

        if (normalized.Equals(oldNormalized, StringComparison.OrdinalIgnoreCase))
        {
            return newNormalized;
        }

        var oldWithSlash = oldNormalized + "/";
        if (normalized.StartsWith(oldWithSlash, StringComparison.OrdinalIgnoreCase))
        {
            return newNormalized + normalized[oldNormalized.Length..];
        }

        return normalized;
    }

    private static bool IsUnderRelativePathPrefix(string relativePath, string prefix)
    {
        var normalized = NormalizeRelativePath(relativePath);
        var prefixNormalized = NormalizeRelativePath(prefix);

        return normalized.Equals(prefixNormalized, StringComparison.OrdinalIgnoreCase)
            || normalized.StartsWith(prefixNormalized + "/", StringComparison.OrdinalIgnoreCase);
    }
}
