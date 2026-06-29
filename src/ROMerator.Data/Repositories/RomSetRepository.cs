using Microsoft.Data.Sqlite;
using ROMerator.Data.Enums;

namespace ROMerator.Data.Repositories;

public sealed class RomSetRepository(SqliteConnectionFactory connectionFactory) : IRomSetRepository
{
    public void ReplaceAutoCollectionPlatformSets(
        long collectionId,
        long platformId,
        IReadOnlyList<RomSetUpsert> sets)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();
        using var transaction = connection.BeginTransaction();

        DeleteAutoCollectionPlatformSets(connection, transaction, collectionId, platformId);

        foreach (var set in sets)
        {
            var setId = InsertSet(connection, transaction, collectionId, platformId, set);
            foreach (var member in set.Members)
            {
                InsertMember(connection, transaction, setId, member);
            }
        }

        transaction.Commit();
    }

    public IReadOnlyList<PlatformRomSet> GetByPlatformId(long platformId)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();
        return LoadSets(connection, "WHERE platform_id = $platformId ORDER BY id;", command =>
        {
            command.Parameters.AddWithValue("$platformId", platformId);
        });
    }

    public IReadOnlyList<PlatformRomSet> GetByCollectionId(long collectionId)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();
        return LoadSets(connection, "WHERE collection_id = $collectionId ORDER BY id;", command =>
        {
            command.Parameters.AddWithValue("$collectionId", collectionId);
        });
    }

    public PlatformRomSet? GetById(long setId)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();
        return LoadSets(connection, "WHERE id = $setId;", command =>
        {
            command.Parameters.AddWithValue("$setId", setId);
        }).FirstOrDefault();
    }

    public PlatformRomSet? GetSetContainingFile(long platformId, long fileId)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT rs.id
            FROM rom_sets rs
            INNER JOIN rom_set_members rsm ON rsm.rom_set_id = rs.id
            WHERE rs.platform_id = $platformId
              AND rsm.file_id = $fileId
            LIMIT 1;
            """;
        command.Parameters.AddWithValue("$platformId", platformId);
        command.Parameters.AddWithValue("$fileId", fileId);

        var result = command.ExecuteScalar();
        if (result is null or DBNull)
        {
            return null;
        }

        return GetById(Convert.ToInt64(result));
    }

    public long CreateSet(long collectionId, long platformId, RomSetUpsert set)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();
        using var transaction = connection.BeginTransaction();

        var setId = InsertSet(connection, transaction, collectionId, platformId, set);
        foreach (var member in set.Members)
        {
            InsertMember(connection, transaction, setId, member);
        }

        transaction.Commit();
        return setId;
    }

    public void UpdateSet(long setId, RomSetUpsert set)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();
        using var transaction = connection.BeginTransaction();

        using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = """
                UPDATE rom_sets
                SET set_type = $setType,
                    primary_file_id = $primaryFileId,
                    display_title = $displayTitle,
                    folder_path = $folderPath,
                    source = $source
                WHERE id = $setId;
                """;
            command.Parameters.AddWithValue("$setId", setId);
            command.Parameters.AddWithValue("$setType", ToSetTypeValue(set.SetType));
            command.Parameters.AddWithValue("$primaryFileId", set.PrimaryFileId);
            command.Parameters.AddWithValue("$displayTitle", set.DisplayTitle);
            command.Parameters.AddWithValue("$folderPath", (object?)set.FolderPath ?? DBNull.Value);
            command.Parameters.AddWithValue("$source", ToSourceValue(set.Source));
            command.ExecuteNonQuery();
        }

        using (var deleteMembers = connection.CreateCommand())
        {
            deleteMembers.Transaction = transaction;
            deleteMembers.CommandText = "DELETE FROM rom_set_members WHERE rom_set_id = $setId;";
            deleteMembers.Parameters.AddWithValue("$setId", setId);
            deleteMembers.ExecuteNonQuery();
        }

        foreach (var member in set.Members)
        {
            InsertMember(connection, transaction, setId, member);
        }

        transaction.Commit();
    }

    public void DeleteSet(long setId)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM rom_sets WHERE id = $setId;";
        command.Parameters.AddWithValue("$setId", setId);
        command.ExecuteNonQuery();
    }

    public IReadOnlyList<RomSetMemberDetail> GetMemberDetails(long setId) =>
        GetMemberDetailsBySetIds([setId]).GetValueOrDefault(setId, []);

    public IReadOnlyDictionary<long, IReadOnlyList<RomSetMemberDetail>> GetMemberDetailsBySetIds(
        IReadOnlyList<long> setIds)
    {
        var membersBySetId = setIds.ToDictionary(id => id, _ => (IReadOnlyList<RomSetMemberDetail>)[], EqualityComparer<long>.Default);
        if (setIds.Count == 0)
        {
            return membersBySetId;
        }

        foreach (var batch in SqliteBatchHelper.Chunk(setIds))
        {
            foreach (var pair in QueryMemberDetailsBySetIds(batch))
            {
                membersBySetId[pair.Key] = pair.Value;
            }
        }

        return membersBySetId;
    }

    private Dictionary<long, IReadOnlyList<RomSetMemberDetail>> QueryMemberDetailsBySetIds(IReadOnlyList<long> setIds)
    {
        var mutableMembers = setIds.ToDictionary(id => id, _ => new List<RomSetMemberDetail>());
        var parameterNames = setIds.Select((_, index) => $"$setId{index}").ToList();

        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT rsm.rom_set_id, f.id, f.filename, f.relative_path, c.root_path, rsm.role
            FROM rom_set_members rsm
            INNER JOIN files f ON f.id = rsm.file_id
            INNER JOIN collections c ON c.id = f.collection_id
            WHERE rsm.rom_set_id IN ({string.Join(", ", parameterNames)})
            ORDER BY rsm.rom_set_id,
                     CASE WHEN rsm.role = 'primary' THEN 0 ELSE 1 END,
                     f.filename COLLATE NOCASE;
            """;

        for (var index = 0; index < setIds.Count; index++)
        {
            command.Parameters.AddWithValue(parameterNames[index], setIds[index]);
        }

        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var setId = reader.GetInt64(0);
            var relativePath = reader.GetString(3);
            var rootPath = reader.GetString(4);
            var absolutePath = Path.GetFullPath(Path.Combine(rootPath, relativePath));

            mutableMembers[setId].Add(new RomSetMemberDetail
            {
                FileId = reader.GetInt64(1),
                Filename = reader.GetString(2),
                AbsolutePath = absolutePath,
                Role = reader.GetString(5)
            });
        }

        return mutableMembers.ToDictionary(
            pair => pair.Key,
            pair => (IReadOnlyList<RomSetMemberDetail>)pair.Value);
    }

    private static void DeleteAutoCollectionPlatformSets(
        SqliteConnection connection,
        SqliteTransaction transaction,
        long collectionId,
        long platformId)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            DELETE FROM rom_sets
            WHERE collection_id = $collectionId
              AND platform_id = $platformId
              AND source = 'auto';
            """;
        command.Parameters.AddWithValue("$collectionId", collectionId);
        command.Parameters.AddWithValue("$platformId", platformId);
        command.ExecuteNonQuery();
    }

    private List<PlatformRomSet> LoadSets(
        SqliteConnection connection,
        string whereClause,
        Action<SqliteCommand>? configure = null)
    {
        var sets = new List<PlatformRomSet>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = $"""
                SELECT id, collection_id, platform_id, set_type, primary_file_id, display_title, folder_path, source
                FROM rom_sets
                {whereClause}
                """;
            configure?.Invoke(command);

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                sets.Add(new PlatformRomSet
                {
                    Id = reader.GetInt64(0),
                    CollectionId = reader.GetInt64(1),
                    PlatformId = reader.GetInt64(2),
                    SetType = ParseSetType(reader.GetString(3)),
                    PrimaryFileId = reader.GetInt64(4),
                    DisplayTitle = reader.GetString(5),
                    FolderPath = reader.IsDBNull(6) ? null : reader.GetString(6),
                    Source = ParseSource(reader.GetString(7)),
                    Members = []
                });
            }
        }

        if (sets.Count == 0)
        {
            return sets;
        }

        var membersBySetId = LoadMembers(connection, sets.Select(set => set.Id).ToList());
        for (var index = 0; index < sets.Count; index++)
        {
            sets[index] = new PlatformRomSet
            {
                Id = sets[index].Id,
                CollectionId = sets[index].CollectionId,
                PlatformId = sets[index].PlatformId,
                SetType = sets[index].SetType,
                PrimaryFileId = sets[index].PrimaryFileId,
                DisplayTitle = sets[index].DisplayTitle,
                FolderPath = sets[index].FolderPath,
                Source = sets[index].Source,
                Members = membersBySetId.GetValueOrDefault(sets[index].Id, [])
            };
        }

        return sets;
    }

    private static long InsertSet(
        SqliteConnection connection,
        SqliteTransaction transaction,
        long collectionId,
        long platformId,
        RomSetUpsert set)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO rom_sets (
                collection_id, platform_id, set_type, primary_file_id, display_title, folder_path, source)
            VALUES (
                $collectionId, $platformId, $setType, $primaryFileId, $displayTitle, $folderPath, $source);
            SELECT last_insert_rowid();
            """;
        command.Parameters.AddWithValue("$collectionId", collectionId);
        command.Parameters.AddWithValue("$platformId", platformId);
        command.Parameters.AddWithValue("$setType", ToSetTypeValue(set.SetType));
        command.Parameters.AddWithValue("$primaryFileId", set.PrimaryFileId);
        command.Parameters.AddWithValue("$displayTitle", set.DisplayTitle);
        command.Parameters.AddWithValue("$folderPath", (object?)set.FolderPath ?? DBNull.Value);
        command.Parameters.AddWithValue("$source", ToSourceValue(set.Source));
        return Convert.ToInt64(command.ExecuteScalar());
    }

    private static void InsertMember(
        SqliteConnection connection,
        SqliteTransaction transaction,
        long setId,
        RomSetMemberUpsert member)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO rom_set_members (rom_set_id, file_id, role)
            VALUES ($setId, $fileId, $role);
            """;
        command.Parameters.AddWithValue("$setId", setId);
        command.Parameters.AddWithValue("$fileId", member.FileId);
        command.Parameters.AddWithValue("$role", member.Role);
        command.ExecuteNonQuery();
    }

    private Dictionary<long, IReadOnlyList<RomSetMemberInfo>> LoadMembers(
        SqliteConnection connection,
        IReadOnlyList<long> setIds)
    {
        var membersBySetId = setIds.ToDictionary(id => id, _ => (IReadOnlyList<RomSetMemberInfo>)[], EqualityComparer<long>.Default);
        if (setIds.Count == 0)
        {
            return membersBySetId;
        }

        foreach (var batch in SqliteBatchHelper.Chunk(setIds))
        {
            foreach (var pair in LoadMembersBatch(connection, batch))
            {
                membersBySetId[pair.Key] = pair.Value;
            }
        }

        return membersBySetId;
    }

    private static Dictionary<long, IReadOnlyList<RomSetMemberInfo>> LoadMembersBatch(
        SqliteConnection connection,
        IReadOnlyList<long> setIds)
    {
        var mutableMembers = setIds.ToDictionary(id => id, _ => new List<RomSetMemberInfo>());
        var parameterNames = setIds.Select((_, index) => $"$setId{index}").ToList();

        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT rom_set_id, file_id, role
            FROM rom_set_members
            WHERE rom_set_id IN ({string.Join(", ", parameterNames)})
            ORDER BY rom_set_id, file_id;
            """;

        for (var index = 0; index < setIds.Count; index++)
        {
            command.Parameters.AddWithValue(parameterNames[index], setIds[index]);
        }

        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var setId = reader.GetInt64(0);
            mutableMembers[setId].Add(new RomSetMemberInfo
            {
                FileId = reader.GetInt64(1),
                Role = reader.GetString(2)
            });
        }

        return mutableMembers.ToDictionary(
            pair => pair.Key,
            pair => (IReadOnlyList<RomSetMemberInfo>)pair.Value);
    }

    private static RomSetType ParseSetType(string value) => value switch
    {
        "folder" => RomSetType.Folder,
        "cue_bin" => RomSetType.CueBin,
        "chd" => RomSetType.Chd,
        "iso" => RomSetType.Iso,
        "archive" => RomSetType.Archive,
        "m3u" => RomSetType.M3u,
        _ => RomSetType.Single
    };

    private static string ToSetTypeValue(RomSetType setType) => setType switch
    {
        RomSetType.Folder => "folder",
        RomSetType.CueBin => "cue_bin",
        RomSetType.Chd => "chd",
        RomSetType.Iso => "iso",
        RomSetType.Archive => "archive",
        RomSetType.M3u => "m3u",
        _ => "single"
    };

    private static RomSetSource ParseSource(string value) =>
        string.Equals(value, "manual", StringComparison.OrdinalIgnoreCase)
            ? RomSetSource.Manual
            : RomSetSource.Auto;

    private static string ToSourceValue(RomSetSource source) =>
        source == RomSetSource.Manual ? "manual" : "auto";

    public int RebaseFolderPaths(long collectionId, string oldRelativeFolderPrefix, string newRelativeFolderPrefix)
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
            SELECT id, folder_path
            FROM rom_sets
            WHERE collection_id = $collectionId
              AND folder_path IS NOT NULL;
            """;
        selectCommand.Parameters.AddWithValue("$collectionId", collectionId);

        var updates = new List<(long SetId, string FolderPath)>();
        using (var reader = selectCommand.ExecuteReader())
        {
            while (reader.Read())
            {
                var setId = reader.GetInt64(0);
                var folderPath = reader.GetString(1);
                if (!IsUnderRelativePathPrefix(folderPath, oldPrefix))
                {
                    continue;
                }

                updates.Add((setId, RebaseRelativePathPrefix(folderPath, oldPrefix, newPrefix)));
            }
        }

        var updated = 0;
        foreach (var (setId, folderPath) in updates)
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                UPDATE rom_sets
                SET folder_path = $folderPath
                WHERE id = $id;
                """;
            command.Parameters.AddWithValue("$id", setId);
            command.Parameters.AddWithValue("$folderPath", folderPath);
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
            UPDATE rom_sets
            SET platform_id = $newPlatformId
            WHERE id IN (
                SELECT DISTINCT rsm.rom_set_id
                FROM rom_set_members rsm
                INNER JOIN files f ON f.id = rsm.file_id
                WHERE f.collection_platform_folder_id = $collectionPlatformFolderId
            );
            """;
        command.Parameters.AddWithValue("$newPlatformId", newPlatformId);
        command.Parameters.AddWithValue("$collectionPlatformFolderId", collectionPlatformFolderId);
        return command.ExecuteNonQuery();
    }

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
