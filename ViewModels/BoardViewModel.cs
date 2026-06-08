using System.Collections.ObjectModel;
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
    }

    public Board Board { get; }

    public string Title => Board.DisplayName();

    /// <summary>Calendar is always auto-sorted by date, so manual reordering is disabled there.</summary>
    public bool AllowsManualReorder => Board != Board.Calendar;

    /// <summary>Only Waiting shows the "sort by date" button.</summary>
    public bool ShowsSortButton => Board == Board.Waiting;

    public ObservableCollection<TodoItemViewModel> Items { get; } = new();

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
           && ReferenceEquals(source, Items);
}
