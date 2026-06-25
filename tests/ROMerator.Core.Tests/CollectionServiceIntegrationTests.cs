using Microsoft.Data.Sqlite;
using ROMerator.Core.Collection;
using ROMerator.Data;
using ROMerator.Data.Repositories;

namespace ROMerator.Core.Tests;

public class CollectionServiceIntegrationTests
{
    [Fact]
    public void GetPlatformCollection_loads_user_database_without_throwing()
    {
        var databasePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ROMerator",
            "romerator.db");

        if (!File.Exists(databasePath))
        {
            return;
        }

        DatabaseInitializer.Initialize(databasePath);

        var connectionFactory = new SqliteConnectionFactory(databasePath);
        var gameFileRepository = new GameFileRepository(connectionFactory);
        var romSetRepository = new RomSetRepository(connectionFactory);
        var collectionService = new CollectionService(gameFileRepository, romSetRepository);

        using var connection = connectionFactory.CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id FROM platforms ORDER BY id LIMIT 1;";
        var platformId = Convert.ToInt64(command.ExecuteScalar());

        var entries = collectionService.GetPlatformCollection(platformId);
        Assert.NotNull(entries);
    }
}
