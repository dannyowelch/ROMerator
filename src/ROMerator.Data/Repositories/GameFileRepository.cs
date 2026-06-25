using Microsoft.Data.Sqlite;
using ROMerator.Data.Entities;
using ROMerator.Data.Enums;

namespace ROMerator.Data.Repositories;

public sealed class GameFileRepository(SqliteConnectionFactory connectionFactory) : IGameFileRepository
{
    public GameFile? GetByAbsolutePath(long platformId, string absolutePath)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, platform_id, scan_location_id, absolute_path, filename, extension,
                   size, mtime_utc, sha1, container_type, status, last_scanned_at
            FROM files
            WHERE platform_id = $platformId AND absolute_path = $absolutePath;
            """;
        command.Parameters.AddWithValue("$platformId", platformId);
        command.Parameters.AddWithValue("$absolutePath", absolutePath);

        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadGameFile(reader) : null;
    }

    public IReadOnlyList<string> GetActivePaths(long platformId, long scanLocationId)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT absolute_path
            FROM files
            WHERE platform_id = $platformId
              AND scan_location_id = $scanLocationId
              AND status = 'active';
            """;
        command.Parameters.AddWithValue("$platformId", platformId);
        command.Parameters.AddWithValue("$scanLocationId", scanLocationId);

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
        var existing = GetByAbsolutePath(file.PlatformId, file.AbsolutePath);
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

    public int MarkMissing(long platformId, long scanLocationId, IReadOnlySet<string> activePaths)
    {
        var existingPaths = GetActivePaths(platformId, scanLocationId);
        var missingPaths = existingPaths.Where(path => !activePaths.Contains(path)).ToList();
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
                WHERE platform_id = $platformId
                  AND scan_location_id = $scanLocationId
                  AND absolute_path = $absolutePath;
                """;
            command.Parameters.AddWithValue("$platformId", platformId);
            command.Parameters.AddWithValue("$scanLocationId", scanLocationId);
            command.Parameters.AddWithValue("$absolutePath", path);
            marked += command.ExecuteNonQuery();
        }

        transaction.Commit();
        return marked;
    }

    public IReadOnlyList<PlatformGameFile> GetByPlatformId(long platformId, bool includeMissing = false)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT f.id, f.platform_id, f.scan_location_id, f.absolute_path, f.filename, f.extension,
                   f.size, f.mtime_utc, f.sha1, f.container_type, f.status, f.last_scanned_at,
                   sl.path,
                   sl.description,
                   (SELECT COUNT(*) FROM archive_entries ae WHERE ae.container_file_id = f.id) AS archive_entry_count
            FROM files f
            LEFT JOIN scan_locations sl ON f.scan_location_id = sl.id
            WHERE f.platform_id = $platformId
            ORDER BY f.filename COLLATE NOCASE;
            """;
        command.Parameters.AddWithValue("$platformId", platformId);

        var results = new List<PlatformGameFile>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var file = new GameFile
            {
                Id = reader.GetInt64(0),
                PlatformId = reader.GetInt64(1),
                ScanLocationId = reader.IsDBNull(2) ? null : reader.GetInt64(2),
                AbsolutePath = reader.GetString(3),
                Filename = reader.GetString(4),
                Extension = reader.IsDBNull(5) ? null : reader.GetString(5),
                Size = reader.GetInt64(6),
                MtimeUtc = DateTime.Parse(reader.GetString(7)),
                Sha1 = reader.IsDBNull(8) ? null : reader.GetString(8),
                ContainerType = ParseContainerType(reader.GetString(9)),
                Status = reader.GetString(10) == "missing" ? FileStatus.Missing : FileStatus.Active,
                LastScannedAt = DateTime.Parse(reader.GetString(11))
            };

            if (!includeMissing && file.Status == FileStatus.Missing)
            {
                continue;
            }

            results.Add(new PlatformGameFile
            {
                File = file,
                ScanLocationPath = reader.IsDBNull(12) ? null : reader.GetString(12),
                ScanLocationDescription = reader.IsDBNull(13) ? null : reader.GetString(13),
                ArchiveEntryCount = reader.GetInt32(14)
            });
        }

        return results;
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

    private long Insert(GameFileUpsert file)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO files (
                platform_id, scan_location_id, absolute_path, filename, extension,
                size, mtime_utc, sha1, container_type, status, last_scanned_at)
            VALUES (
                $platformId, $scanLocationId, $absolutePath, $filename, $extension,
                $size, $mtimeUtc, $sha1, $containerType, 'active', datetime('now'));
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
            SET scan_location_id = $scanLocationId,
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
        command.Parameters.AddWithValue("$platformId", file.PlatformId);
        command.Parameters.AddWithValue("$scanLocationId", file.ScanLocationId);
        command.Parameters.AddWithValue("$absolutePath", file.AbsolutePath);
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
            && existing.MtimeUtc == file.MtimeUtc
            && existing.ContainerType == file.ContainerType
            && string.Equals(existing.Sha1, file.Sha1, StringComparison.OrdinalIgnoreCase);
    }

    private static GameFile ReadGameFile(SqliteDataReader reader)
    {
        return new GameFile
        {
            Id = reader.GetInt64(0),
            PlatformId = reader.GetInt64(1),
            ScanLocationId = reader.IsDBNull(2) ? null : reader.GetInt64(2),
            AbsolutePath = reader.GetString(3),
            Filename = reader.GetString(4),
            Extension = reader.IsDBNull(5) ? null : reader.GetString(5),
            Size = reader.GetInt64(6),
            MtimeUtc = DateTime.Parse(reader.GetString(7)),
            Sha1 = reader.IsDBNull(8) ? null : reader.GetString(8),
            ContainerType = ParseContainerType(reader.GetString(9)),
            Status = reader.GetString(10) == "missing" ? FileStatus.Missing : FileStatus.Active,
            LastScannedAt = DateTime.Parse(reader.GetString(11))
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
}
