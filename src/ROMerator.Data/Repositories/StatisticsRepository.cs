using Microsoft.Data.Sqlite;

namespace ROMerator.Data.Repositories;

public sealed class StatisticsRepository(SqliteConnectionFactory connectionFactory) : IStatisticsRepository
{
    public IReadOnlyList<EntityFileStats> GetFileStatsByCollection()
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT c.id, c.name, COUNT(f.id), COALESCE(SUM(f.size), 0)
            FROM collections c
            LEFT JOIN files f ON f.collection_id = c.id AND f.status = 'active'
            GROUP BY c.id, c.name
            ORDER BY COALESCE(SUM(f.size), 0) DESC, COUNT(f.id) DESC, c.name COLLATE NOCASE;
            """;

        return ReadEntityFileStats(command);
    }

    public IReadOnlyList<EntityFileStats> GetFileStatsByPlatform()
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT p.id, p.name, COUNT(f.id), COALESCE(SUM(f.size), 0)
            FROM platforms p
            LEFT JOIN files f ON f.platform_id = p.id AND f.status = 'active'
            GROUP BY p.id, p.name
            ORDER BY COALESCE(SUM(f.size), 0) DESC, COUNT(f.id) DESC, p.name COLLATE NOCASE;
            """;

        return ReadEntityFileStats(command);
    }

    public IReadOnlyList<LabelCountStats> GetExtensionBreakdown()
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT COALESCE(NULLIF(TRIM(extension), ''), '(none)') AS label,
                   COUNT(*) AS count,
                   COALESCE(SUM(size), 0) AS total_bytes
            FROM files
            WHERE status = 'active'
            GROUP BY label
            ORDER BY count DESC, label COLLATE NOCASE;
            """;

        return ReadLabelCountStats(command);
    }

    public IReadOnlyList<LabelCountStats> GetContainerTypeBreakdown()
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT container_type AS label,
                   COUNT(*) AS count,
                   COALESCE(SUM(size), 0) AS total_bytes
            FROM files
            WHERE status = 'active'
            GROUP BY container_type
            ORDER BY count DESC, container_type COLLATE NOCASE;
            """;

        return ReadLabelCountStats(command);
    }

    public IReadOnlyList<LabelCountStats> GetFileStatusBreakdown()
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT status AS label,
                   COUNT(*) AS count,
                   COALESCE(SUM(size), 0) AS total_bytes
            FROM files
            GROUP BY status
            ORDER BY count DESC, status COLLATE NOCASE;
            """;

        return ReadLabelCountStats(command);
    }

    public Sha1DuplicateStats GetFileSha1DuplicateStats()
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            WITH grouped AS (
                SELECT sha1,
                       COUNT(*) AS file_count,
                       SUM(size) AS total_bytes,
                       MAX(size) AS max_bytes
                FROM files
                WHERE status = 'active'
                  AND sha1 IS NOT NULL
                  AND TRIM(sha1) <> ''
                GROUP BY sha1
                HAVING COUNT(*) > 1
            )
            SELECT COALESCE(SUM(file_count), 0),
                   COUNT(*),
                   COALESCE(SUM(total_bytes - max_bytes), 0)
            FROM grouped;
            """;

        using var reader = command.ExecuteReader();
        return reader.Read()
            ? new Sha1DuplicateStats(reader.GetInt32(0), reader.GetInt32(1), reader.GetInt64(2))
            : new Sha1DuplicateStats(0, 0, 0);
    }

    public Sha1DuplicateStats GetInnerSha1DuplicateStats()
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            WITH grouped AS (
                SELECT ae.sha1,
                       COUNT(*) AS entry_count,
                       SUM(ae.size) AS total_bytes,
                       MAX(ae.size) AS max_bytes
                FROM archive_entries ae
                INNER JOIN files f ON f.id = ae.container_file_id AND f.status = 'active'
                WHERE ae.sha1 IS NOT NULL
                  AND TRIM(ae.sha1) <> ''
                GROUP BY ae.sha1
                HAVING COUNT(*) > 1
            )
            SELECT COALESCE(SUM(entry_count), 0),
                   COUNT(*),
                   COALESCE(SUM(total_bytes - max_bytes), 0)
            FROM grouped;
            """;

        using var reader = command.ExecuteReader();
        return reader.Read()
            ? new Sha1DuplicateStats(reader.GetInt32(0), reader.GetInt32(1), reader.GetInt64(2))
            : new Sha1DuplicateStats(0, 0, 0);
    }

    public RomSetCoverageStats GetRomSetCoverageStats()
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT
                (SELECT COUNT(*) FROM rom_sets) AS rom_set_count,
                (SELECT COUNT(DISTINCT rsm.file_id)
                 FROM rom_set_members rsm
                 INNER JOIN files f ON f.id = rsm.file_id AND f.status = 'active') AS files_in_sets,
                (SELECT COUNT(*)
                 FROM files f
                 WHERE f.status = 'active'
                   AND NOT EXISTS (
                       SELECT 1 FROM rom_set_members rsm WHERE rsm.file_id = f.id)) AS standalone_files;
            """;

        using var reader = command.ExecuteReader();
        return reader.Read()
            ? new RomSetCoverageStats(reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2))
            : new RomSetCoverageStats(0, 0, 0);
    }

    public long GetTotalActiveBytes()
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COALESCE(SUM(size), 0) FROM files WHERE status = 'active';";
        return Convert.ToInt64(command.ExecuteScalar());
    }

    public int GetTotalActiveFileCount()
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM files WHERE status = 'active';";
        return Convert.ToInt32(command.ExecuteScalar());
    }

    private static List<EntityFileStats> ReadEntityFileStats(SqliteCommand command)
    {
        var results = new List<EntityFileStats>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            results.Add(new EntityFileStats(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.GetInt32(2),
                reader.GetInt64(3)));
        }

        return results;
    }

    private static List<LabelCountStats> ReadLabelCountStats(SqliteCommand command)
    {
        var results = new List<LabelCountStats>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            results.Add(new LabelCountStats(
                reader.GetString(0),
                reader.GetInt32(1),
                reader.GetInt64(2)));
        }

        return results;
    }
}
