namespace ROMerator.Core.Scanning;

public static class DirectoryEnumerator
{
    public static IEnumerable<string> EnumerateCandidateFiles(
        string rootDirectory,
        RomExtensionFilter? extensionFilter = null)
    {
        extensionFilter ??= RomExtensionFilter.Default;

        if (!Directory.Exists(rootDirectory))
        {
            yield break;
        }

        var pending = new Stack<string>();
        pending.Push(rootDirectory);

        while (pending.Count > 0)
        {
            var currentDirectory = pending.Pop();

            IEnumerable<string> subdirectories;
            try
            {
                subdirectories = Directory.EnumerateDirectories(currentDirectory);
            }
            catch (UnauthorizedAccessException)
            {
                continue;
            }
            catch (DirectoryNotFoundException)
            {
                continue;
            }

            foreach (var subdirectory in subdirectories)
            {
                if (!RomExtensionFilter.ShouldSkipDirectory(subdirectory))
                {
                    pending.Push(subdirectory);
                }
            }

            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(currentDirectory);
            }
            catch (UnauthorizedAccessException)
            {
                continue;
            }
            catch (DirectoryNotFoundException)
            {
                continue;
            }

            foreach (var file in files)
            {
                if (extensionFilter.ShouldScanFile(file))
                {
                    yield return file;
                }
            }
        }
    }
}
