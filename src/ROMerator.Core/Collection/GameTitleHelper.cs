namespace ROMerator.Core.Collection;

public static class GameTitleHelper
{
    public static string FromFilename(string filename)
    {
        if (string.IsNullOrWhiteSpace(filename))
        {
            return "Unknown";
        }

        var withoutExtension = Path.GetFileNameWithoutExtension(filename.Trim());
        return string.IsNullOrWhiteSpace(withoutExtension) ? filename.Trim() : withoutExtension;
    }
}
