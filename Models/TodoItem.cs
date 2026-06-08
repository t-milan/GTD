namespace GTD.Models;

/// <summary>
/// A GTD task. This is a plain persistence entity; the UI binds to a wrapping
/// view-model rather than to this type directly.
/// </summary>
public class TodoItem
{
    public int Id { get; set; }

    public string Title { get; set; } = string.Empty;

    /// <summary>Free-form notes. May contain multiple lines.</summary>
    public string? Comment { get; set; }

    public Board Board { get; set; }

    /// <summary>Manual ordering within the owning board. Lower comes first.</summary>
    public int SortOrder { get; set; }

    /// <summary>
    /// Shared reminder/calendar date. Required for <see cref="Board.Waiting"/> (reminder)
    /// and <see cref="Board.Calendar"/> (the calendar date); optional elsewhere.
    /// </summary>
    public DateTime? ScheduledDate { get; set; }

    /// <summary>Optional due date, independent of <see cref="ScheduledDate"/>.</summary>
    public DateTime? DueDate { get; set; }

    /// <summary>Optional person responsible, used for <see cref="Board.Waiting"/> items.</summary>
    public string? ResponsiblePerson { get; set; }

    /// <summary>Space-separated context tags (e.g. "@home @office"). No behaviour yet.</summary>
    public string? Contexts { get; set; }

    /// <summary>When set, the item has been checked off and is hidden from the user.</summary>
    public bool IsArchived { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public DateTime? CompletedAt { get; set; }

    public ICollection<Project> Projects { get; set; } = new List<Project>();
}
