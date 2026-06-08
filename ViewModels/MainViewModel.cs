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

    private readonly Dictionary<Board, BoardViewModel> boardsByKind = new();
    private readonly Dictionary<Project, ProjectViewModel> projectVmByModel = new();
    private readonly HashSet<TodoItemViewModel> pendingNewItems = new();

    private static readonly Board[] BoardOrder =
    {
        Board.Inbox, Board.NextActions, Board.Waiting, Board.Calendar, Board.Someday
    };

    private TodoItemViewModel? selectedItem;

    public MainViewModel(IGtdDataService data, IDialogService dialogs)
    {
        this.data = data;
        this.dialogs = dialogs;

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
        RecomputeAllHanging();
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
                return;
            }

            item.Title = title;
            pendingNewItems.Remove(item);
            data.AddItem(item.Model);
            data.SaveChanges();
            RecomputeAllHanging();
        }
        else
        {
            if (title.Length > 0)
            {
                item.Title = title;
            }
            data.SaveChanges();
        }
    }

    public void ToggleComplete(TodoItemViewModel item)
    {
        var affectedProjects = item.Projects.ToList();

        item.Model.IsArchived = true;
        item.Model.CompletedAt = DateTime.Now;

        boardsByKind[item.Board].Items.Remove(item);
        if (ReferenceEquals(selectedItem, item))
        {
            selectedItem = null;
        }

        if (!pendingNewItems.Remove(item))
        {
            data.SaveChanges();
        }

        var newlyHanging = RecomputeHanging(affectedProjects);
        foreach (var project in newlyHanging)
        {
            dialogs.ShowMessage(
                "Project has no active tasks",
                $"Project \"{project.DisplayName}\" has no more active tasks!");
        }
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

        if (item.Board == Board.Calendar)
        {
            SortBoard(boardsByKind[Board.Calendar]);
        }

        data.SaveChanges();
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

        var ivm = new TodoItemViewModel(model, Array.Empty<ProjectViewModel>(), this);
        board.Items.Insert(0, ivm);
        pendingNewItems.Add(ivm);

        if (board.Board == Board.Calendar)
        {
            SortBoard(board);
        }
        Reindex(board);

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
        RecomputeAllHanging();
        SelectItem(ivm);
    }

    public void MoveItem(TodoItemViewModel item, BoardViewModel targetBoard, int insertIndex)
    {
        var sourceBoard = boardsByKind[item.Board];
        var sameBoard = ReferenceEquals(sourceBoard, targetBoard);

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

        // Moving into/out of Someday changes active status, which can affect project hanging.
        if (!sameBoard)
        {
            RecomputeAllHanging();
        }
    }

    public void SortBoardByDate(BoardViewModel board)
    {
        SortBoard(board);
        data.SaveChanges();
    }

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
