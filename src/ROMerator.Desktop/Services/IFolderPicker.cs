namespace ROMerator.Desktop.Services;

public interface IFolderPicker
{
    string? PickFolder(string? initialDirectory);
}
