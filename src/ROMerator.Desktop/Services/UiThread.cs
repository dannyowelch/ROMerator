using System.Windows;
using System.Windows.Threading;

namespace ROMerator.Desktop.Services;

internal static class UiThread
{
    public static Task RunAsync(Action action, DispatcherPriority priority = DispatcherPriority.Background)
    {
        var dispatcher = Application.Current.Dispatcher;
        if (dispatcher.CheckAccess())
        {
            action();
            return Task.CompletedTask;
        }

        return dispatcher.InvokeAsync(action, priority).Task;
    }

    public static Task<T> RunAsync<T>(Func<T> func, DispatcherPriority priority = DispatcherPriority.Background)
    {
        var dispatcher = Application.Current.Dispatcher;
        if (dispatcher.CheckAccess())
        {
            return Task.FromResult(func());
        }

        return dispatcher.InvokeAsync(func, priority).Task;
    }
}
