namespace ROMerator.Desktop.ViewModels;

public enum FolderSyncReplacementKind
{
    Prompt,
    Remove,
    Rename
}

public sealed class FolderSyncReplacementOption
{
    public FolderSyncReplacementKind Kind { get; init; }

    public string? NewFolderName { get; init; }

    public required string DisplayName { get; init; }

    public static FolderSyncReplacementOption CreatePrompt() =>
        new() { Kind = FolderSyncReplacementKind.Prompt, DisplayName = "(Select action...)" };

    public static FolderSyncReplacementOption CreateRemove() =>
        new() { Kind = FolderSyncReplacementKind.Remove, DisplayName = "Remove mapping" };

    public static FolderSyncReplacementOption CreateRename(string folderName) =>
        new()
        {
            Kind = FolderSyncReplacementKind.Rename,
            NewFolderName = folderName,
            DisplayName = $"Rename to \"{folderName}\""
        };
}
