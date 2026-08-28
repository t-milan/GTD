using CommunityToolkit.Mvvm.Input;

namespace GTD.ViewModels;

/// <summary>
/// A read-only projection of a task's due date onto the Calendar board, shown as the task's
/// title with a "Due: date" line beneath. The underlying task still lives on its own board;
/// this is purely a calendar marker.
/// </summary>
public sealed partial class DueMarkerViewModel
{
    private readonly TodoItemViewModel item;
    private readonly IShellCoordinator coordinator;

    public DueMarkerViewModel(TodoItemViewModel item, IShellCoordinator coordinator)
    {
        this.item = item;
        this.coordinator = coordinator;
    }

    /// <summary>The underlying task; the marker's visibility follows its project-filter match.</summary>
    public TodoItemViewModel Item => item;

    public DateTime DueDate => item.DueDate ?? DateTime.MaxValue;

    public string DisplayText => item.Title;

    public string DueDateDisplay => $"Due: {DueDate:ddd d MMM yyyy}";

    public DueState DueState => item.DueState;

    public bool DueDateIsBold => item.DueDateIsBold;

    /// <summary>Opens the underlying task's editor.</summary>
    [RelayCommand]
    private void Open() => coordinator.OpenEditor(item);
}
