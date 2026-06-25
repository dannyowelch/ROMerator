using Microsoft.Data.Sqlite;

namespace ROMerator.Data.Repositories;

public sealed class GlobalOptionsRepository(SqliteConnectionFactory connectionFactory) : IGlobalOptionsRepository
{
    public string? GetOptionsJson()
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT options_json FROM global_options WHERE id = 1;";

        var result = command.ExecuteScalar();
        return result is null or DBNull ? null : Convert.ToString(result);
    }

    public void SaveOptionsJson(string optionsJson)
    {
        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO global_options (id, options_json)
            VALUES (1, $optionsJson)
            ON CONFLICT(id) DO UPDATE SET options_json = excluded.options_json;
            """;
        command.Parameters.AddWithValue("$optionsJson", optionsJson);
        command.ExecuteNonQuery();
    }
}
