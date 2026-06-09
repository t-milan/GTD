using System.Collections.ObjectModel;
using System.Collections.Specialized;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GongSolutions.Wpf.DragDrop;
using GTD.Models;

namespace GTD.ViewModels;

/// <summary>
/// One of the five task lists (Inbox, Next Actions, Waiting, Calendar, Someday). Acts as the
/// gong-wpf-dragdrop drop target for its column and hands moves to the shell coordinator.
/// </summary>
public sealed partial class BoardViewModel : ObservableObject, IDropTarget
{
    private readonly IShellCoordinator coordinator;

    public BoardViewModel(Board board, IShellCoordinator coordinator)
    {
        Board = board;
        this.coordinator = coordinator;

        // Normal boards display their items directly; Calendar's Entries is a merged,
        // date-sorted view (real items + due markers) maintained by the coordinator.
        if (board != Board.Calendar)
        {
            Items.CollectionChanged += MirrorItemsToEntries;
        }
    }

    public Board Board { get; }

    public string Title => Board.DisplayName();

    /// <summary>Calendar is always auto-sorted by date, so manual reordering is disabled there.</summary>
    public bool AllowsManualReorder => Board != Board.Calendar;

    /// <summary>Only Waiting shows the "sort by date" button.</summary>
    public bool ShowsSortButton => Board == Board.Waiting;

    /// <summary>The board's real tasks. All logic (ordering, persistence, hanging) uses this.</summary>
    public ObservableCollection<TodoItemViewModel> Items { get; } = new();

    /// <summary>
    /// What the column actually renders. For normal boards this mirrors <see cref="Items"/>;
    /// for Calendar it also contains <see cref="DueMarkerViewModel"/> entries.
    /// </summary>
    public ObservableCollection<object> Entries { get; } = new();

    private void MirrorItemsToEntries(object? sender, NotifyCollectionChangedEventArgs e)
    {
        switch (e.Action)
        {
            case NotifyCollectionChangedAction.Add:
                Entries.Insert(e.NewStartingIndex, e.NewItems![0]!);
                break;
            case NotifyCollectionChangedAction.Remove:
                Entries.RemoveAt(e.OldStartingIndex);
                break;
            case NotifyCollectionChangedAction.Move:
                Entries.Move(e.OldStartingIndex, e.NewStartingIndex);
                break;
            case NotifyCollectionChangedAction.Replace:
                Entries[e.NewStartingIndex] = e.NewItems![0]!;
                break;
            case NotifyCollectionChangedAction.Reset:
                Entries.Clear();
                foreach (var item in Items)
                {
                    Entries.Add(item);
                }
                break;
        }
    }

    [RelayCommand]
    private void AddItem() => coordinator.AddItem(this);

    [RelayCommand]
    private void SortByDate() => coordinator.SortBoardByDate(this);

    // --- IDropTarget (gong-wpf-dragdrop) ---

    public void DragOver(IDropInfo dropInfo)
    {
        if (dropInfo.Data is not TodoItemViewModel)
        {
            return;
        }

        // Reject reordering within Calendar (it stays auto-sorted), but allow drops from
        // other boards into Calendar.
        var isSameBoardReorder = ReferenceEquals(dropInfo.DragInfo?.SourceItem, dropInfo.Data)
                                 && IsSourceThisBoard(dropInfo);
        if (!AllowsManualReorder && isSameBoardReorder)
        {
            return;
        }

        dropInfo.Effects = System.Windows.DragDropEffects.Move;
        dropInfo.DropTargetAdorner = DropTargetAdorners.Insert;
    }

    public void Drop(IDropInfo dropInfo)
    {
        if (dropInfo.Data is not TodoItemViewModel item)
        {
            return;
        }

        coordinator.MoveItem(item, this, dropInfo.InsertIndex);
    }

    private bool IsSourceThisBoard(IDropInfo dropInfo)
        => dropInfo.DragInfo?.SourceCollection is System.Collections.IEnumerable source
           && ReferenceEquals(source, Entries);
}
