using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GTD.Models;
using GTD.Services;

namespace GTD.ViewModels;

/// <summary>
/// The application shell. Owns the boards and projects, loads data, and centralises every
/// cross-cutting GTD rule (date prompts, archiving, ordering, project-hanging, persistence).
/// </summary>
public sealed partial class MainViewModel : ObservableObject, IShellCoordinator
{
    private readonly IGtdDataService data;
    private readonly IDialogService dialogs;
    private readonly AppSettings settings;

    private readonly Dictionary<Board, BoardViewModel> boardsByKind = new();
    private readonly Dictionary<Project, ProjectViewModel> projectVmByModel = new();
    private readonly HashSet<TodoItemViewModel> pendingNewItems = new();

    /// <summary>Undo closures, most recent last. See <see cref="Undo"/>.</summary>
    private readonly List<Action> undoStack = new();
    private const int MaxUndoActions = 100;

    private static readonly Board[] BoardOrder =
    {
        Board.Inbox, Board.NextActions, Board.Waiting, Board.Calendar, Board.Someday
    };

    private TodoItemViewModel? selectedItem;

    /// <summary>When set, only cards tagged with this project are shown on the boards.</summary>
    private ProjectViewModel? projectFilter;

    public MainViewModel(IGtdDataService data, IDialogService dialogs, AppSettings settings)
    {
        this.data = data;
        this.dialogs = dialogs;
        this.settings = settings;

        ProjectsBoard = new ProjectsBoardViewModel(this);

        foreach (var kind in BoardOrder)
        {
            var board = new BoardViewModel(kind, this);
            Boards.Add(board);
            boardsByKind[kind] = board;
        }
    }

    public ObservableCollection<BoardViewModel> Boards { get; } = new();

    public ProjectsBoardViewModel ProjectsBoard { get; }

    public int DueSoonDays => settings.DueSoonDays;

    /// <summary>Loads persisted data into the boards. Call once at startup.</summary>
    public void Load()
    {
        data.Initialize();
        var (items, projects) = data.Load();

        foreach (var project in projects)
        {
            var pvm = new ProjectViewModel(project, this);
            projectVmByModel[project] = pvm;
            ProjectsBoard.Projects.Add(pvm);
        }

        foreach (var item in items.OrderBy(i => i.SortOrder))
        {
            var itemProjects = item.Projects.Select(p => projectVmByModel[p]);
            var ivm = new TodoItemViewModel(item, itemProjects, this);
            boardsByKind[item.Board].Items.Add(ivm);
        }

        SortBoard(boardsByKind[Board.Calendar]);
        RefreshCalendar();
        RecomputeAllHanging();
    }

    /// <summary>
    /// Builds the daily overdue toast body, or null if nothing is overdue. Rebuilt on every
    /// firing so still-overdue items keep being reported.
    /// </summary>
    public string? BuildOverdueMessage()
    {
        var today = DateTime.Today;
        var lines = new List<string>();

        foreach (var board in Boards)
        {
            foreach (var item in board.Items)
            {
                if (item.ScheduledDate is { } scheduled && scheduled.Date < today)
                {
                    lines.Add($"Reminder: {item.Title}");
                }
            }
        }

        foreach (var board in Boards)
        {
            foreach (var item in board.Items)
            {
                if (item.DueDate is { } due && due.Date < today)
                {
                    lines.Add($"Overdue: {item.Title}");
                }
            }
        }

        return lines.Count == 0 ? null : string.Join(Environment.NewLine, lines);
    }

    // ---------------------------------------------------------------- Undo

    /// <summary>
    /// Reverts the most recent undoable action (bound to Ctrl+Z). Completing a task and
    /// drag-drop moves are undoable; actions are reverted newest-first.
    /// </summary>
    [RelayCommand]
    private void Undo()
    {
        if (undoStack.Count == 0)
        {
            return;
        }

        var action = undoStack[^1];
        undoStack.RemoveAt(undoStack.Count - 1);
        action();
    }

    private void PushUndo(Action undo)
    {
        if (undoStack.Count == MaxUndoActions)
        {
            undoStack.RemoveAt(0);
        }
        undoStack.Add(undo);
    }

    // ---------------------------------------------------------------- Card actions

    public void SelectItem(TodoItemViewModel item)
    {
        if (ReferenceEquals(selectedItem, item))
        {
            return;
        }

        if (selectedItem is not null)
        {
            selectedItem.IsSelected = false;
            selectedItem.IsEditingTitle = false;
        }

        selectedItem = item;
        item.IsSelected = true;
    }

    public void BeginTitleEdit(TodoItemViewModel item)
    {
        SelectItem(item);
        item.IsEditingTitle = true;
    }

    public void CommitTitleEdit(TodoItemViewModel item)
    {
        item.IsEditingTitle = false;
        var title = (item.Title ?? string.Empty).Trim();

        if (pendingNewItems.Contains(item))
        {
            if (title.Length == 0)
            {
                // A freshly-created item that was never named: discard it.
                pendingNewItems.Remove(item);
                boardsByKind[item.Board].Items.Remove(item);
                if (ReferenceEquals(selectedItem, item))
                {
                    selectedItem = null;
                }
                RefreshCalendar();
                return;
            }

            item.Title = title;
            pendingNewItems.Remove(item);
            data.AddItem(item.Model);
            data.SaveChanges();
            RefreshCalendar();
            RecomputeAllHanging();
        }
        else
        {
            if (title.Length > 0)
            {
                item.Title = title;
            }
            data.SaveChanges();
            RefreshCalendar(); // a due marker's title text may have changed
        }
    }

    public void ToggleComplete(TodoItemViewModel item)
    {
        var affectedProjects = item.Projects.ToList();
        var board = boardsByKind[item.Board];
        var index = board.Items.IndexOf(item);

        item.Model.IsArchived = true;
        item.Model.CompletedAt = DateTime.Now;

        board.Items.Remove(item);
        if (ReferenceEquals(selectedItem, item))
        {
            selectedItem = null;
        }

        var wasPending = pendingNewItems.Remove(item);
        if (!wasPending)
        {
            data.SaveChanges();
        }

        PushUndo(() => RestoreCompleted(item, index, wasPending));

        RefreshCalendar();
        var newlyHanging = RecomputeHanging(affectedProjects);
        foreach (var project in newlyHanging)
        {
            dialogs.ShowMessage(
                "Project has no active tasks",
                $"Project \"{project.DisplayName}\" has no more active tasks!");
        }
    }

    /// <summary>Undo for <see cref="ToggleComplete"/>: un-archives the item and puts it back.</summary>
    private void RestoreCompleted(TodoItemViewModel item, int index, bool wasPending)
    {
        item.Model.IsArchived = false;
        item.Model.CompletedAt = null;
        item.IsCompleted = false;

        var board = boardsByKind[item.Board];
        board.Items.Insert(Math.Clamp(index, 0, board.Items.Count), item);
        Reindex(board);
        ApplyProjectFilter(item); // the filter may have changed while the item was archived

        if (wasPending)
        {
            pendingNewItems.Add(item);
        }
        else
        {
            data.SaveChanges();
        }

        RefreshCalendar();
        RecomputeAllHanging();
    }

    public void OpenEditor(TodoItemViewModel item)
    {
        SelectItem(item);

        var selected = item.Projects.ToList();
        var editVm = new EditItemViewModel("Edit item", item.Model, ProjectsBoard.Projects, selected);
        if (!dialogs.ShowEditItem(editVm))
        {
            return;
        }

        item.Title = editVm.Title?.Trim() ?? string.Empty;
        item.Comment = editVm.Comment;
        item.ScheduledDate = editVm.ScheduledDate;
        item.DueDate = editVm.DueDate;
        item.ResponsiblePerson = editVm.ResponsiblePerson;
        item.Contexts = editVm.Contexts;
        ReconcileProjects(item, editVm);
        item.RefreshDerived();
        ApplyProjectFilter(item); // its project tags may have changed

        if (item.Board == Board.Calendar)
        {
            SortBoard(boardsByKind[Board.Calendar]);
        }

        data.SaveChanges();
        RefreshCalendar();
        RecomputeAllHanging();
    }

    // ---------------------------------------------------------------- Board actions

    public void AddItem(BoardViewModel board)
    {
        var model = new TodoItem { Board = board.Board };

        if (board.Board.RequiresScheduledDate())
        {
            var prompt = new DateReminderViewModel(board.Board, null, null);
            if (!dialogs.ShowDateReminder(prompt))
            {
                return; // cancelled → item is not created
            }

            model.ScheduledDate = prompt.Date;
            if (board.Board == Board.Waiting)
            {
                model.ResponsiblePerson = prompt.ResponsiblePerson;
            }
        }

        // A brand-new item has no project tags yet, so an active filter would hide its
        // inline title editor. Show everything again instead.
        SetProjectFilter(null);

        var ivm = new TodoItemViewModel(model, Array.Empty<ProjectViewModel>(), this);
        board.Items.Insert(0, ivm);
        pendingNewItems.Add(ivm);

        if (board.Board == Board.Calendar)
        {
            SortBoard(board);
        }
        Reindex(board);
        RefreshCalendar();

        SelectItem(ivm);
        ivm.IsEditingTitle = true; // focus the inline title editor
    }

    /// <summary>Tray "New item" entry point.</summary>
    [RelayCommand]
    private void NewItem() => AddItemViaDialog();

    /// <summary>Creates an Inbox item via the full metadata dialog (used by the tray menu).</summary>
    public void AddItemViaDialog()
    {
        var model = new TodoItem { Board = Board.Inbox };
        var editVm = new EditItemViewModel("New item", model, ProjectsBoard.Projects, Array.Empty<ProjectViewModel>());
        if (!dialogs.ShowEditItem(editVm))
        {
            return; // cancelled → item is not created
        }

        SetProjectFilter(null); // make sure the new item is visible

        var ivm = new TodoItemViewModel(model, Array.Empty<ProjectViewModel>(), this);
        var inbox = boardsByKind[Board.Inbox];
        inbox.Items.Insert(0, ivm);
        Reindex(inbox);
        data.AddItem(model);

        ivm.Title = editVm.Title?.Trim() ?? string.Empty;
        ivm.Comment = editVm.Comment;
        ivm.ScheduledDate = editVm.ScheduledDate;
        ivm.DueDate = editVm.DueDate;
        ivm.ResponsiblePerson = editVm.ResponsiblePerson;
        ivm.Contexts = editVm.Contexts;
        ReconcileProjects(ivm, editVm);

        data.SaveChanges();
        RefreshCalendar();
        RecomputeAllHanging();
        SelectItem(ivm);
    }

    public void MoveItem(TodoItemViewModel item, BoardViewModel targetBoard, int insertIndex)
    {
        var sourceBoard = boardsByKind[item.Board];
        var sameBoard = ReferenceEquals(sourceBoard, targetBoard);

        // Captured before the date prompt, which may overwrite them.
        var previousBoard = item.Board;
        var previousScheduled = item.ScheduledDate;
        var previousResponsible = item.ResponsiblePerson;

        // Entering Waiting/Calendar requires a date. Only prompt when the item doesn't already
        // have one (a reminder/calendar date carried over from another board is reused as-is).
        if (!sameBoard && targetBoard.Board.RequiresScheduledDate() && item.ScheduledDate is null)
        {
            if (!PromptForDate(item, targetBoard.Board))
            {
                return;
            }
        }

        var oldIndex = sourceBoard.Items.IndexOf(item);
        if (oldIndex < 0)
        {
            return;
        }

        PushUndo(() => RestoreMoved(item, previousBoard, oldIndex, previousScheduled, previousResponsible));

        sourceBoard.Items.RemoveAt(oldIndex);

        if (sameBoard && insertIndex > oldIndex)
        {
            insertIndex--;
        }
        insertIndex = Math.Clamp(insertIndex, 0, targetBoard.Items.Count);
        targetBoard.Items.Insert(insertIndex, item);

        if (!sameBoard)
        {
            item.Board = targetBoard.Board;
        }

        if (targetBoard.Board == Board.Calendar)
        {
            SortBoard(targetBoard);
        }

        Reindex(sourceBoard);
        if (!sameBoard)
        {
            Reindex(targetBoard);
        }

        if (!pendingNewItems.Contains(item))
        {
            data.SaveChanges();
        }

        RefreshCalendar();

        // Moving into/out of Someday changes active status, which can affect project hanging.
        if (!sameBoard)
        {
            RecomputeAllHanging();
        }
    }

    /// <summary>Undo for <see cref="MoveItem"/>: returns the item to its previous board and
    /// position, restoring any date/responsible-person the move's prompt overwrote.</summary>
    private void RestoreMoved(TodoItemViewModel item, Board previousBoard, int previousIndex,
        DateTime? previousScheduled, string? previousResponsible)
    {
        var currentBoard = boardsByKind[item.Board];
        if (!currentBoard.Items.Remove(item))
        {
            return; // item no longer on a board (e.g. discarded while still unnamed)
        }

        item.Board = previousBoard;
        item.ScheduledDate = previousScheduled;
        item.ResponsiblePerson = previousResponsible;

        var board = boardsByKind[previousBoard];
        board.Items.Insert(Math.Clamp(previousIndex, 0, board.Items.Count), item);
        if (previousBoard == Board.Calendar)
        {
            SortBoard(board);
        }

        Reindex(currentBoard);
        Reindex(board);

        if (!pendingNewItems.Contains(item))
        {
            data.SaveChanges();
        }

        RefreshCalendar();
        RecomputeAllHanging();
    }

    public void SortBoardByDate(BoardViewModel board)
    {
        SortBoard(board);
        data.SaveChanges();
    }

    // ---------------------------------------------------------------- Project filter

    public void ToggleProjectFilter(ProjectViewModel project)
        => SetProjectFilter(ReferenceEquals(projectFilter, project) ? null : project);

    private void SetProjectFilter(ProjectViewModel? project)
    {
        if (projectFilter is not null)
        {
            projectFilter.IsFilterActive = false;
        }

        projectFilter = project;

        if (project is not null)
        {
            project.IsFilterActive = true;
        }

        ApplyProjectFilter();
    }

    private void ApplyProjectFilter()
    {
        foreach (var board in Boards)
        {
            foreach (var item in board.Items)
            {
                ApplyProjectFilter(item);
            }
        }
    }

    private void ApplyProjectFilter(TodoItemViewModel item)
        => item.MatchesFilter = projectFilter is null || item.Projects.Contains(projectFilter);

    // ---------------------------------------------------------------- Project actions

    public bool RenameProject(ProjectViewModel project, string newName)
    {
        newName = newName.Trim();
        if (newName.Length == 0)
        {
            return false;
        }

        if (NameTaken(newName, project))
        {
            dialogs.ShowMessage("Name taken", $"A project named \"{newName}\" already exists.");
            return false;
        }

        project.ApplyName(newName);
        data.SaveChanges();
        return true;
    }

    public void AddProject()
    {
        var name = GenerateUniqueProjectName("New Project");
        var model = new Project { Name = name, SortOrder = ProjectsBoard.Projects.Count };
        data.AddProject(model);
        data.SaveChanges();

        var pvm = new ProjectViewModel(model, this);
        projectVmByModel[model] = pvm;
        ProjectsBoard.Projects.Add(pvm);
        pvm.IsHanging = true; // brand-new project has no active tasks yet
        pvm.BeginEditCommand.Execute(null);
    }

    public void DeleteProject(ProjectViewModel project)
    {
        if (!dialogs.Confirm("Delete project",
                $"Delete project \"{project.DisplayName}\"? It will be removed from all tasks."))
        {
            return;
        }

        if (ReferenceEquals(projectFilter, project))
        {
            SetProjectFilter(null);
        }

        foreach (var board in Boards)
        {
            foreach (var item in board.Items.ToList())
            {
                if (item.Projects.Contains(project))
                {
                    Dissociate(item, project);
                }
            }
        }

        projectVmByModel.Remove(project.Model);
        ProjectsBoard.Projects.Remove(project);
        data.RemoveProject(project.Model);
        data.SaveChanges();
    }

    // ---------------------------------------------------------------- Helpers

    private bool PromptForDate(TodoItemViewModel item, Board board)
    {
        var prompt = new DateReminderViewModel(board, item.ScheduledDate, item.ResponsiblePerson);
        if (!dialogs.ShowDateReminder(prompt))
        {
            return false;
        }

        item.ScheduledDate = prompt.Date;
        if (board == Board.Waiting)
        {
            item.ResponsiblePerson = prompt.ResponsiblePerson;
        }
        return true;
    }

    private void ReconcileProjects(TodoItemViewModel item, EditItemViewModel edit)
    {
        foreach (var selection in edit.Projects)
        {
            if (selection.IsNew)
            {
                if (selection.IsSelected)
                {
                    Associate(item, GetOrCreateProject(selection.Name));
                }
                continue;
            }

            var project = selection.Existing!;
            var alreadyLinked = item.Projects.Contains(project);
            if (selection.IsSelected && !alreadyLinked)
            {
                Associate(item, project);
            }
            else if (!selection.IsSelected && alreadyLinked)
            {
                Dissociate(item, project);
            }
        }
    }

    private ProjectViewModel GetOrCreateProject(string name)
    {
        var existing = ProjectsBoard.Projects
            .FirstOrDefault(p => string.Equals(p.DisplayName, name, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            return existing;
        }

        var model = new Project { Name = name, SortOrder = ProjectsBoard.Projects.Count };
        data.AddProject(model);
        var pvm = new ProjectViewModel(model, this);
        projectVmByModel[model] = pvm;
        ProjectsBoard.Projects.Add(pvm);
        return pvm;
    }

    private static void Associate(TodoItemViewModel item, ProjectViewModel project)
    {
        if (!item.Projects.Contains(project))
        {
            item.Projects.Add(project);
            item.Model.Projects.Add(project.Model);
        }
    }

    private static void Dissociate(TodoItemViewModel item, ProjectViewModel project)
    {
        item.Projects.Remove(project);
        item.Model.Projects.Remove(project.Model);
    }

    private bool NameTaken(string name, ProjectViewModel? except) =>
        ProjectsBoard.Projects.Any(p =>
            !ReferenceEquals(p, except) &&
            string.Equals(p.DisplayName, name, StringComparison.OrdinalIgnoreCase));

    private string GenerateUniqueProjectName(string baseName)
    {
        if (!NameTaken(baseName, null))
        {
            return baseName;
        }

        for (var i = 2; ; i++)
        {
            var candidate = $"{baseName} {i}";
            if (!NameTaken(candidate, null))
            {
                return candidate;
            }
        }
    }

    private static void Reindex(BoardViewModel board)
    {
        for (var i = 0; i < board.Items.Count; i++)
        {
            board.Items[i].Model.SortOrder = i;
        }
    }

    private void SortBoard(BoardViewModel board)
    {
        var ordered = board.Items
            .OrderBy(i => i.ScheduledDate ?? DateTime.MaxValue)
            .ToList();

        for (var i = 0; i < ordered.Count; i++)
        {
            if (!ReferenceEquals(board.Items[i], ordered[i]))
            {
                board.Items.Move(board.Items.IndexOf(ordered[i]), i);
            }
        }

        Reindex(board);
    }

    /// <summary>
    /// Rebuilds the Calendar's display list: real calendar items (by scheduled date) merged
    /// with due-date markers for every task that has a due date, all sorted ascending.
    /// </summary>
    private void RefreshCalendar()
    {
        var calendar = boardsByKind[Board.Calendar];
        var entries = new List<(DateTime Date, object Entry)>();

        foreach (var item in calendar.Items)
        {
            entries.Add((item.ScheduledDate ?? DateTime.MaxValue, item));
        }

        foreach (var board in Boards)
        {
            foreach (var item in board.Items)
            {
                if (item.DueDate is { } due)
                {
                    entries.Add((due, new DueMarkerViewModel(item, this)));
                }
            }
        }

        calendar.Entries.Clear();
        foreach (var entry in entries.OrderBy(e => e.Date))
        {
            calendar.Entries.Add(entry.Entry);
        }
    }

    private void RecomputeAllHanging()
    {
        foreach (var project in ProjectsBoard.Projects)
        {
            project.IsHanging = ActiveCount(project) == 0;
        }
    }

    private IReadOnlyList<ProjectViewModel> RecomputeHanging(IEnumerable<ProjectViewModel> candidates)
    {
        var newlyHanging = new List<ProjectViewModel>();
        foreach (var project in candidates.Distinct())
        {
            var was = project.IsHanging;
            var now = ActiveCount(project) == 0;
            project.IsHanging = now;
            if (now && !was)
            {
                newlyHanging.Add(project);
            }
        }
        return newlyHanging;
    }

    private int ActiveCount(ProjectViewModel project)
    {
        var count = 0;
        foreach (var board in Boards)
        {
            if (!board.Board.CountsAsActive())
            {
                continue;
            }

            foreach (var item in board.Items)
            {
                if (item.Projects.Contains(project))
                {
                    count++;
                }
            }
        }
        return count;
    }
}
