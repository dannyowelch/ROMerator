using System.Windows;

namespace ROMerator.Desktop.Services;

public interface IPlatformPrimaryCollectionsEditorLauncher
{
    bool Launch(Window owner);
}
