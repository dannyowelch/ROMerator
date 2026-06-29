using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;

namespace ROMerator.Desktop.Collections;

/// <summary>
/// ObservableCollection that can replace all items with a single Reset notification
/// instead of one Add notification per item (critical for large library grids).
/// </summary>
public sealed class BulkObservableCollection<T> : ObservableCollection<T>
{
    public void ReplaceAll(IEnumerable<T> items)
    {
        CheckReentrancy();
        Items.Clear();
        foreach (var item in items)
        {
            Items.Add(item);
        }

        OnPropertyChanged(EventArgsCache.Count);
        OnPropertyChanged(EventArgsCache.Indexer);
        OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
    }

    private static class EventArgsCache
    {
        internal static readonly PropertyChangedEventArgs Count = new(nameof(ObservableCollection<T>.Count));
        internal static readonly PropertyChangedEventArgs Indexer = new("Item[]");
    }
}
