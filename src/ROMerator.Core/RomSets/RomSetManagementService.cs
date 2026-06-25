using ROMerator.Core.RomCollections;
using ROMerator.Data.Enums;
using ROMerator.Data.Repositories;

namespace ROMerator.Core.RomSets;

public sealed class RomSetManagementService
{
    private readonly IRomSetRepository _romSetRepository;
    private readonly IGameFileRepository _gameFileRepository;

    public RomSetManagementService(
        IRomSetRepository romSetRepository,
        IGameFileRepository gameFileRepository)
    {
        _romSetRepository = romSetRepository;
        _gameFileRepository = gameFileRepository;
    }

    public IReadOnlyList<RomSetMemberDetail> GetMemberDetails(long setId) =>
        _romSetRepository.GetMemberDetails(setId);

    public long CreateManualFolderSet(long platformId, IReadOnlyList<long> fileIds, string? displayTitle = null)
    {
        if (fileIds.Count == 0)
        {
            throw new InvalidOperationException("Select at least one file to group.");
        }

        var filesWithContext = ResolveFiles(platformId, fileIds);
        var files = filesWithContext.Select(item => item.File).ToList();
        EnsureFilesAreLoose(files);
        EnsureFilesNotInManualSet(platformId, fileIds);
        EnsureSameCollection(files);

        var folderPath = ResolveCommonFolderRelativePath(filesWithContext);
        var title = displayTitle?.Trim();
        if (string.IsNullOrWhiteSpace(title))
        {
            title = !string.IsNullOrWhiteSpace(folderPath)
                ? Path.GetFileName(folderPath.TrimEnd('/'))
                : files[0].Filename;
        }

        var primary = Scanning.FolderSetDetector.PickPrimaryFile(files);
        var upsert = BuildFolderUpsert(primary, files, title!, folderPath, RomSetSource.Manual);
        return _romSetRepository.CreateSet(files[0].CollectionId, platformId, upsert);
    }

    public void AddFilesToSet(long setId, IReadOnlyList<long> fileIds)
    {
        var romSet = _romSetRepository.GetById(setId)
            ?? throw new InvalidOperationException("ROM set was not found.");

        if (romSet.SetType != RomSetType.Folder)
        {
            throw new InvalidOperationException("Only folder sets support adding files.");
        }

        if (fileIds.Count == 0)
        {
            return;
        }

        var existingMemberIds = romSet.Members.Select(member => member.FileId).ToHashSet();
        var newFilesWithContext = ResolveFiles(romSet.PlatformId, fileIds)
            .Where(item => !existingMemberIds.Contains(item.File.Id))
            .ToList();

        if (newFilesWithContext.Count == 0)
        {
            return;
        }

        var newFiles = newFilesWithContext.Select(item => item.File).ToList();
        EnsureFilesAreLoose(newFiles);
        EnsureFilesNotInManualSet(romSet.PlatformId, newFiles.Select(file => file.Id).ToList(), setId);

        var mergedFiles = romSet.Members
            .Select(member => _gameFileRepository.GetByPlatformId(romSet.PlatformId)
                .First(item => item.File.Id == member.FileId).File)
            .Concat(newFiles)
            .DistinctBy(file => file.Id)
            .ToList();

        var primary = mergedFiles.FirstOrDefault(file => file.Id == romSet.PrimaryFileId)
            ?? Scanning.FolderSetDetector.PickPrimaryFile(mergedFiles);

        var upsert = BuildFolderUpsert(
            primary,
            mergedFiles,
            romSet.DisplayTitle,
            romSet.FolderPath,
            RomSetSource.Manual);

        _romSetRepository.UpdateSet(setId, upsert);
    }

    public void RemoveFileFromSet(long setId, long fileId)
    {
        var romSet = _romSetRepository.GetById(setId)
            ?? throw new InvalidOperationException("ROM set was not found.");

        if (romSet.SetType != RomSetType.Folder)
        {
            throw new InvalidOperationException("Only folder sets support removing files.");
        }

        var remainingMemberIds = romSet.Members
            .Select(member => member.FileId)
            .Where(memberFileId => memberFileId != fileId)
            .ToList();

        if (remainingMemberIds.Count <= 1)
        {
            _romSetRepository.DeleteSet(setId);
            return;
        }

        var remainingFiles = ResolveFiles(romSet.PlatformId, remainingMemberIds)
            .Select(item => item.File)
            .ToList();
        var primary = remainingFiles.FirstOrDefault(file => file.Id == romSet.PrimaryFileId && file.Id != fileId)
            ?? Scanning.FolderSetDetector.PickPrimaryFile(remainingFiles);

        var upsert = BuildFolderUpsert(
            primary,
            remainingFiles,
            romSet.DisplayTitle,
            romSet.FolderPath,
            RomSetSource.Manual);

        _romSetRepository.UpdateSet(setId, upsert);
    }

    public void DissolveSet(long setId)
    {
        _ = _romSetRepository.GetById(setId)
            ?? throw new InvalidOperationException("ROM set was not found.");

        _romSetRepository.DeleteSet(setId);
    }

    public void ConvertSetToManual(long setId)
    {
        var romSet = _romSetRepository.GetById(setId)
            ?? throw new InvalidOperationException("ROM set was not found.");

        if (romSet.Source == RomSetSource.Manual)
        {
            return;
        }

        if (romSet.SetType != RomSetType.Folder)
        {
            throw new InvalidOperationException("Only folder sets can be converted to manual grouping.");
        }

        var files = ResolveFiles(
            romSet.PlatformId,
            romSet.Members.Select(member => member.FileId).ToList())
            .Select(item => item.File)
            .ToList();

        var primary = files.FirstOrDefault(file => file.Id == romSet.PrimaryFileId)
            ?? Scanning.FolderSetDetector.PickPrimaryFile(files);

        var upsert = BuildFolderUpsert(
            primary,
            files,
            romSet.DisplayTitle,
            romSet.FolderPath,
            RomSetSource.Manual);

        _romSetRepository.UpdateSet(setId, upsert);
    }

    private List<PlatformGameFile> ResolveFiles(long platformId, IReadOnlyList<long> fileIds)
    {
        var filesById = _gameFileRepository.GetByPlatformId(platformId)
            .ToDictionary(item => item.File.Id, item => item);

        var files = new List<PlatformGameFile>();
        foreach (var fileId in fileIds.Distinct())
        {
            if (!filesById.TryGetValue(fileId, out var file))
            {
                throw new InvalidOperationException($"File {fileId} was not found on this platform.");
            }

            files.Add(file);
        }

        return files;
    }

    private static void EnsureFilesAreLoose(IReadOnlyList<Data.Entities.GameFile> files)
    {
        if (files.Any(file => file.ContainerType != ContainerType.None))
        {
            throw new InvalidOperationException("Only loose files can be grouped into folder sets.");
        }
    }

    private static void EnsureSameCollection(IReadOnlyList<Data.Entities.GameFile> files)
    {
        if (files.Select(file => file.CollectionId).Distinct().Count() > 1)
        {
            throw new InvalidOperationException("Selected files must belong to the same collection.");
        }
    }

    private void EnsureFilesNotInManualSet(long platformId, IReadOnlyList<long> fileIds, long? exceptSetId = null)
    {
        foreach (var fileId in fileIds)
        {
            var existingSet = _romSetRepository.GetSetContainingFile(platformId, fileId);
            if (existingSet is null || existingSet.Id == exceptSetId)
            {
                continue;
            }

            if (existingSet.Source == RomSetSource.Manual)
            {
                throw new InvalidOperationException(
                    $"'{existingSet.DisplayTitle}' already includes one of the selected files.");
            }
        }
    }

    private static string? ResolveCommonFolderRelativePath(IReadOnlyList<PlatformGameFile> files)
    {
        var directories = files
            .Select(file => Path.GetDirectoryName(
                CollectionPathResolver.ResolveAbsolutePath(file.CollectionRootPath, file.File.RelativePath)))
            .Where(directory => !string.IsNullOrWhiteSpace(directory))
            .Select(directory => CollectionPathResolver.ToRelativePath(
                files[0].CollectionRootPath,
                Path.GetFullPath(directory!)))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return directories.Count == 1 ? directories[0] : null;
    }

    private static RomSetUpsert BuildFolderUpsert(
        Data.Entities.GameFile primary,
        IReadOnlyList<Data.Entities.GameFile> files,
        string displayTitle,
        string? folderPath,
        RomSetSource source)
    {
        return new RomSetUpsert
        {
            SetType = RomSetType.Folder,
            PrimaryFileId = primary.Id,
            DisplayTitle = displayTitle,
            FolderPath = folderPath,
            Source = source,
            Members = files
                .Select(file => new RomSetMemberUpsert
                {
                    FileId = file.Id,
                    Role = file.Id == primary.Id ? "primary" : "member"
                })
                .ToList()
        };
    }
}
