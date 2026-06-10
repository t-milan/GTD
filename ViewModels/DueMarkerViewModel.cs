using CommunityToolkit.Mvvm.Input;

namespace GTD.ViewModels;

/// <summary>
/// A read-only projection of a task's due date onto the Calendar board, shown as "Due: title".
/// The underlying task still lives on its own board; this is purely a calendar marker.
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

    public DateTime DueDate => item.DueDate ?? DateTime.MaxValue;

    public string DisplayText => $"Due: {item.Title}";

    public string DueDateDisplay => DueDate.ToString("ddd d MMM yyyy");

    public DueState DueState => item.DueState;

    public bool DueDateIsBold => item.DueDateIsBold;

    /// <summary>Opens the underlying task's editor.</summary>
    [RelayCommand]
    private void Open() => coordinator.OpenEditor(item);
}
