using System.Windows;
using ROMerator.Data;

namespace ROMerator.Desktop;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DatabaseInitializer.Initialize(DatabasePaths.GetDefaultDatabasePath());
    }
}
