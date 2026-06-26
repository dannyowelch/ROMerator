using ROMerator.Core.RomCollections;
using ROMerator.Data.Entities;
using ROMerator.Data.Repositories;

namespace ROMerator.Core.Scanning;

public sealed record FolderSetCandidate(
    string FolderRelativePath,
    string DisplayTitle,
    GameFile PrimaryFile,
    IReadOnlyList<GameFile> MemberFiles);

public static class FolderSetDetector
{
    public static IReadOnlyList<FolderSetCandidate> Detect(
        RomCollection collection,
        IReadOnlyList<PlatformGameFile> platformFiles,
        IReadOnlyDictionary<long, string> folderRoots,
        ISet<long> excludedFileIds)
    {
        var candidates = new List<FolderSetCandidate>();

        var looseFiles = platformFiles
            .Where(item => item.File.ContainerType == Data.Enums.ContainerType.None
                && !excludedFileIds.Contains(item.File.Id))
            .ToList();

        var groups = looseFiles.GroupBy(item => (
            FolderId: item.File.CollectionPlatformFolderId,
            ParentDirectory: Path.GetDirectoryName(
                CollectionPathResolver.ResolveAbsolutePath(collection.RootPath, item.File.RelativePath))
                ?? string.Empty));

        foreach (var group in groups)
        {
            if (!folderRoots.TryGetValue(group.Key.FolderId, out var scanRoot))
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

            var folderAbsolutePath = Path.GetFullPath(group.Key.ParentDirectory);
            var folderRelativePath = CollectionPathResolver.ToRelativePath(collection.RootPath, folderAbsolutePath);
            var displayTitle = Path.GetFileName(folderAbsolutePath.TrimEnd(
                Path.DirectorySeparatorChar,
                Path.AltDirectorySeparatorChar));

            if (string.IsNullOrWhiteSpace(displayTitle))
            {
                continue;
            }

            if (displayTitle.Equals(".m3u_discs", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            candidates.Add(new FolderSetCandidate(
                folderRelativePath,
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
