using System.Collections.ObjectModel;
using System.Collections.Specialized;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GTD.Models;

namespace GTD.ViewModels;

/// <summary>
/// Bindable wrapper around a <see cref="TodoItem"/>. Properties write straight through to the
/// entity so the data service's change tracker persists edits on the next save.
/// </summary>
public sealed partial class TodoItemViewModel : ObservableObject
{
    private readonly TodoItem model;
    private readonly IShellCoordinator coordinator;

    public TodoItemViewModel(TodoItem model, IEnumerable<ProjectViewModel> projects, IShellCoordinator coordinator)
    {
        this.model = model;
        this.coordinator = coordinator;
        Projects = new ObservableCollection<ProjectViewModel>(projects);
        Projects.CollectionChanged += OnProjectsChanged;
    }

    public TodoItem Model => model;

    public int Id => model.Id;

    /// <summary>The shared project view-models this item is tagged with.</summary>
    public ObservableCollection<ProjectViewModel> Projects { get; }

    public bool HasProjects => Projects.Count > 0;

    private void OnProjectsChanged(object? sender, NotifyCollectionChangedEventArgs e)
        => OnPropertyChanged(nameof(HasProjects));

    public string Title
    {
        get => model.Title;
        set => SetProperty(model.Title, value, model, (m, v) => m.Title = v);
    }

    public string? Comment
    {
        get => model.Comment;
        set
        {
            if (SetProperty(model.Comment, value, model, (m, v) => m.Comment = v))
            {
                OnPropertyChanged(nameof(CommentPreview));
                OnPropertyChanged(nameof(HasComment));
            }
        }
    }

    public Board Board
    {
        get => model.Board;
        set
        {
            if (SetProperty(model.Board, value, model, (m, v) => m.Board = v))
            {
                OnPropertyChanged(nameof(DateState));
                OnPropertyChanged(nameof(ShowDateUnderTitle));
                OnPropertyChanged(nameof(ShowScheduledInMeta));
            }
        }
    }

    public DateTime? ScheduledDate
    {
        get => model.ScheduledDate;
        set
        {
            if (SetProperty(model.ScheduledDate, value, model, (m, v) => m.ScheduledDate = v))
            {
                OnPropertyChanged(nameof(DateState));
                OnPropertyChanged(nameof(ScheduledDateDisplay));
                OnPropertyChanged(nameof(HasScheduledDate));
                OnPropertyChanged(nameof(ShowDateUnderTitle));
                OnPropertyChanged(nameof(ShowScheduledInMeta));
            }
        }
    }

    public DateTime? DueDate
    {
        get => model.DueDate;
        set
        {
            if (SetProperty(model.DueDate, value, model, (m, v) => m.DueDate = v))
            {
                OnPropertyChanged(nameof(HasDueDate));
                OnPropertyChanged(nameof(DueDateText));
                OnPropertyChanged(nameof(DueState));
                OnPropertyChanged(nameof(DueDateIsBold));
            }
        }
    }

    public string? ResponsiblePerson
    {
        get => model.ResponsiblePerson;
        set
        {
            if (SetProperty(model.ResponsiblePerson, value, model, (m, v) => m.ResponsiblePerson = v))
            {
                OnPropertyChanged(nameof(HasResponsiblePerson));
            }
        }
    }

    public string? Contexts
    {
        get => model.Contexts;
        set => SetProperty(model.Contexts, value, model, (m, v) => m.Contexts = v);
    }

    // --- Derived display members ---

    public bool HasComment => !string.IsNullOrWhiteSpace(model.Comment);

    /// <summary>First line of the comment; gains a trailing ellipsis when more lines follow.</summary>
    public string? CommentPreview
    {
        get
        {
            if (string.IsNullOrWhiteSpace(model.Comment))
            {
                return null;
            }

            var lines = model.Comment.Replace("\r\n", "\n").Split('\n');
            var first = lines[0].TrimEnd();
            var hasMore = lines.Length > 1 && lines.Skip(1).Any(l => l.Trim().Length > 0);
            return hasMore ? first + " …" : first;
        }
    }

    public bool HasScheduledDate => model.ScheduledDate.HasValue;
    public string? ScheduledDateDisplay => model.ScheduledDate?.ToString("ddd d MMM yyyy");

    /// <summary>Calendar cards show their date prominently under the title.</summary>
    public bool ShowDateUnderTitle => model.Board == Board.Calendar && model.ScheduledDate.HasValue;

    /// <summary>Other boards show the scheduled date in the bottom metadata line.</summary>
    public bool ShowScheduledInMeta => model.Board != Board.Calendar && model.ScheduledDate.HasValue;

    public bool HasDueDate => model.DueDate.HasValue;

    private int? DaysUntilDue =>
        model.DueDate is { } due ? (due.Date - DateTime.Today).Days : null;

    /// <summary>Relative due-date label, e.g. "Overdue", "Due today", "Due in 2d".</summary>
    public string? DueDateText => DaysUntilDue switch
    {
        null => null,
        < 0 => "Overdue",
        0 => "Due today",
        1 => "Due tomorrow",
        { } days => $"Due in {days}d"
    };

    public DueState DueState => DaysUntilDue switch
    {
        null => DueState.None,
        < 0 => DueState.Overdue,
        0 => DueState.Today,
        _ => DueState.Future
    };

    /// <summary>True when the due date falls within the configured "soon" window (or is past).</summary>
    public bool DueDateIsBold => DaysUntilDue is { } days && days <= coordinator.DueSoonDays;

    public bool HasResponsiblePerson => !string.IsNullOrWhiteSpace(model.ResponsiblePerson);

    /// <summary>Date-based highlight, interpreted relative to the board the card sits on.</summary>
    public DateState DateState
    {
        get
        {
            if (model.ScheduledDate is not { } scheduled)
            {
                return DateState.Normal;
            }

            var today = DateTime.Today;
            var date = scheduled.Date;

            return model.Board switch
            {
                Board.Calendar when date < today => DateState.Overdue,
                Board.Calendar when date == today => DateState.Today,
                Board.Calendar => DateState.Future,
                // On every other board the scheduled date is a reminder.
                _ when date < today => DateState.Overdue,
                _ when date == today => DateState.ReminderToday,
                _ => DateState.Normal
            };
        }
    }

    /// <summary>Re-evaluates derived members that the wrapper can't observe directly
    /// (e.g. after a project rename or an out-of-band edit).</summary>
    public void RefreshDerived()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Comment));
        OnPropertyChanged(nameof(CommentPreview));
        OnPropertyChanged(nameof(HasComment));
        OnPropertyChanged(nameof(ScheduledDateDisplay));
        OnPropertyChanged(nameof(HasScheduledDate));
        OnPropertyChanged(nameof(ShowDateUnderTitle));
        OnPropertyChanged(nameof(ShowScheduledInMeta));
        OnPropertyChanged(nameof(DueDateText));
        OnPropertyChanged(nameof(DueState));
        OnPropertyChanged(nameof(DueDateIsBold));
        OnPropertyChanged(nameof(HasDueDate));
        OnPropertyChanged(nameof(HasResponsiblePerson));
        OnPropertyChanged(nameof(DateState));
        OnPropertyChanged(nameof(HasProjects));
    }

    // --- Interaction state ---

    /// <summary>
    /// False when an active project filter hides this card. Maintained by the coordinator;
    /// the card's visibility binds to it.
    /// </summary>
    [ObservableProperty]
    private bool matchesFilter = true;

    [ObservableProperty]
    private bool isSelected;

    [ObservableProperty]
    private bool isEditingTitle;

    /// <summary>
    /// Bound to the card's checkbox. Checking it completes (archives) the item; it is never
    /// unchecked because completed items are hidden.
    /// </summary>
    [ObservableProperty]
    private bool isCompleted;

    partial void OnIsCompletedChanged(bool value)
    {
        if (value)
        {
            coordinator.ToggleComplete(this);
        }
    }

    [RelayCommand]
    private void Select() => coordinator.SelectItem(this);

    [RelayCommand]
    private void OpenEditor() => coordinator.OpenEditor(this);

    [RelayCommand]
    private void BeginTitleEdit() => coordinator.BeginTitleEdit(this);

    [RelayCommand]
    private void CommitTitleEdit() => coordinator.CommitTitleEdit(this);
}
