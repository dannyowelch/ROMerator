namespace ROMerator.Core.Collection;

public static class FileSizeFormatter
{
    private static readonly string[] Suffixes = ["B", "KB", "MB", "GB", "TB"];

    public static string Format(long bytes)
    {
        if (bytes < 0)
        {
            return "0 B";
        }

        var size = (double)bytes;
        var suffixIndex = 0;

        while (size >= 1024 && suffixIndex < Suffixes.Length - 1)
        {
            size /= 1024;
            suffixIndex++;
        }

        return suffixIndex == 0
            ? $"{bytes} {Suffixes[suffixIndex]}"
            : $"{size:0.##} {Suffixes[suffixIndex]}";
    }
}
