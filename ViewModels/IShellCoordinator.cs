using GTD.Models;

namespace GTD.ViewModels;

/// <summary>
/// Implemented by <see cref="MainViewModel"/>. Boards and cards delegate user intent here so
/// that the shell can apply cross-cutting rules (date prompts, archiving, project-hanging,
/// ordering, persistence) in one place rather than scattering them across leaf view-models.
/// </summary>
public interface IShellCoordinator
{
    /// <summary>Number of days within which a due date is emphasised (from settings).</summary>
    int DueSoonDays { get; }

    // --- Card-level actions ---
    void SelectItem(TodoItemViewModel item);
    void ToggleComplete(TodoItemViewModel item);
    void OpenEditor(TodoItemViewModel item);
    void BeginTitleEdit(TodoItemViewModel item);
    void CommitTitleEdit(TodoItemViewModel item);

    // --- Board-level actions ---
    /// <summary>Handles the board's "+" button.</summary>
    void AddItem(BoardViewModel board);

    /// <summary>Sorts the board's items ascending by scheduled/reminder date (Waiting's button).</summary>
    void SortBoardByDate(BoardViewModel board);

    /// <summary>
    /// Performs a drag-drop move of <paramref name="item"/> into <paramref name="targetBoard"/>
    /// at <paramref name="insertIndex"/> (covers both reordering within a board and moving
    /// between boards). May be vetoed by a cancelled date prompt.
    /// </summary>
    void MoveItem(TodoItemViewModel item, BoardViewModel targetBoard, int insertIndex);

    // --- Project-level actions ---
    /// <summary>
    /// Toggles the board-wide card filter for <paramref name="project"/> (a click on its row):
    /// activates it, switches to it from another project, or clears it when already active.
    /// </summary>
    void ToggleProjectFilter(ProjectViewModel project);

    /// <summary>Attempts to rename a project; returns false if the new name is taken/invalid.</summary>
    bool RenameProject(ProjectViewModel project, string newName);

    void AddProject();

    void DeleteProject(ProjectViewModel project);
}
