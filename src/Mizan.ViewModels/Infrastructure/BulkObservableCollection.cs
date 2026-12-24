using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;

namespace Mizan.ViewModels.Infrastructure;

/// <summary>
/// An ObservableCollection that can swap its whole content with ONE change notice instead of one per item.
/// A list control redraws on every notice: filling a table with 500 tickets one by one made it re-measure 500 times,
/// filling it with <see cref="ReplaceAll"/> makes it do the work once.
/// </summary>
public sealed class BulkObservableCollection<T> : ObservableCollection<T>
{
    public BulkObservableCollection() { }
    public BulkObservableCollection(IEnumerable<T> items) : base(items) { }

    /// <summary>Replaces everything with <paramref name="items"/>; the list control is told once.</summary>
    public void ReplaceAll(IEnumerable<T> items)
    {
        CheckReentrancy();
        Items.Clear();
        foreach (T item in items) Items.Add(item);
        RaiseReset();
    }

    /// <summary>Empties the list with one notice (and none at all when it already is empty).</summary>
    public void Empty()
    {
        if (Items.Count == 0) return;
        CheckReentrancy();
        Items.Clear();
        RaiseReset();
    }

    void RaiseReset()
    {
        OnPropertyChanged(new PropertyChangedEventArgs(nameof(Count)));
        OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
        OnCollectionChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
    }
}
