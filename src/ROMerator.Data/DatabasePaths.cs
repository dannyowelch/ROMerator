namespace ROMerator.Data;

public static class DatabasePaths
{
    public static string GetDefaultDatabasePath()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var directory = Path.Combine(appData, "ROMerator");
        Directory.CreateDirectory(directory);
        return Path.Combine(directory, "romerator.db");
    }
}
