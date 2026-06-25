using ROMerator.Data.Entities;
using ROMerator.Data.Repositories;

namespace ROMerator.Core.Scanning;

public sealed record FolderSetCandidate(
    string FolderPath,
    string DisplayTitle,
    GameFile PrimaryFile,
    IReadOnlyList<GameFile> MemberFiles);

public static class FolderSetDetector
{
    public static IReadOnlyList<FolderSetCandidate> Detect(
        IReadOnlyList<PlatformGameFile> platformFiles,
        IReadOnlyDictionary<long, string> scanLocationPaths,
        ISet<long> excludedFileIds)
    {
        var candidates = new List<FolderSetCandidate>();

        var looseFiles = platformFiles
            .Where(item => item.File.ContainerType == Data.Enums.ContainerType.None
                && !excludedFileIds.Contains(item.File.Id))
            .ToList();

        var groups = looseFiles.GroupBy(item => (
            ScanLocationId: item.File.ScanLocationId,
            ParentDirectory: Path.GetDirectoryName(item.File.AbsolutePath) ?? string.Empty));

        foreach (var group in groups)
        {
            if (group.Key.ScanLocationId is not long scanLocationId
                || !scanLocationPaths.TryGetValue(scanLocationId, out var scanRoot))
            {
                continue;
            }

            if (PathsEqual(group.Key.ParentDirectory, scanRoot))
            {
                continue;
            }

            var memberFiles = group.Select(item => item.File).OrderBy(file => file.Filename).ToList();
            if (memberFiles.Count == 0)
            {
                continue;
            }

            var folderPath = Path.GetFullPath(group.Key.ParentDirectory);
            var displayTitle = Path.GetFileName(folderPath.TrimEnd(
                Path.DirectorySeparatorChar,
                Path.AltDirectorySeparatorChar));

            if (string.IsNullOrWhiteSpace(displayTitle))
            {
                continue;
            }

            candidates.Add(new FolderSetCandidate(
                folderPath,
                displayTitle,
                PickPrimaryFile(memberFiles),
                memberFiles));
        }

        return candidates;
    }

    public static GameFile PickPrimaryFile(IReadOnlyList<GameFile> files)
    {
        var cueFile = files.FirstOrDefault(file =>
            string.Equals(file.Extension, ".cue", StringComparison.OrdinalIgnoreCase));
        if (cueFile is not null)
        {
            return cueFile;
        }

        return files.OrderByDescending(file => file.Size).ThenBy(file => file.Filename).First();
    }

    private static bool PathsEqual(string left, string right)
    {
        var normalizedLeft = Path.GetFullPath(left)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var normalizedRight = Path.GetFullPath(right)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return string.Equals(normalizedLeft, normalizedRight, StringComparison.OrdinalIgnoreCase);
    }
}
