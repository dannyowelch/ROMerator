using System.Windows;
using System.Windows.Threading;

namespace ROMerator.Desktop.Services;

/// <summary>
/// Coalesces frequent UI updates (e.g. scan progress) onto the dispatcher at a bounded rate.
/// </summary>
internal sealed class UiThrottler
{
    private readonly TimeSpan _interval;
    private readonly Dispatcher _dispatcher;
    private Action? _pending;
    private DateTime _lastRun = DateTime.MinValue;
    private DispatcherTimer? _timer;

    public UiThrottler(TimeSpan interval)
    {
        _interval = interval;
        _dispatcher = Application.Current.Dispatcher;
    }

    public void Post(Action action)
    {
        _pending = action;

        if (_timer is null)
        {
            _timer = new DispatcherTimer { Interval = _interval };
            _timer.Tick += (_, _) =>
            {
                _timer.Stop();
                Flush();
            };
        }

        var elapsed = DateTime.UtcNow - _lastRun;
        if (elapsed >= _interval)
        {
            if (_timer.IsEnabled)
            {
                _timer.Stop();
            }

            _dispatcher.BeginInvoke(DispatcherPriority.Background, Flush);
            return;
        }

        if (!_timer.IsEnabled)
        {
            _timer.Interval = _interval - elapsed;
            _timer.Start();
        }
    }

    private void Flush()
    {
        _lastRun = DateTime.UtcNow;
        _pending?.Invoke();
        _pending = null;
    }
}
