namespace ROMerator.Desktop.Services;

/// <summary>
/// Reports progress on the calling thread instead of marshaling to the UI synchronization context.
/// </summary>
internal sealed class BackgroundProgress<T>(Action<T> handler) : IProgress<T>
{
    public void Report(T value) => handler(value);
}
