namespace GTD.Models;

/// <summary>
/// The GTD lists that a <see cref="TodoItem"/> can live on. "Projects" is intentionally
/// not part of this enum: projects are tags, not tasks, and are modelled separately.
/// </summary>
public enum Board
{
    Inbox,
    NextActions,
    Waiting,
    Calendar,
    Someday
}

public static class BoardExtensions
{
    /// <summary>
    /// Boards whose unchecked items count as "active" for the purpose of project-hanging
    /// detection. Note that <see cref="Board.Someday"/> is deliberately excluded.
    /// </summary>
    public static bool CountsAsActive(this Board board) =>
        board is Board.Inbox or Board.NextActions or Board.Waiting or Board.Calendar;

    /// <summary>Boards that require every item to carry a <see cref="TodoItem.ScheduledDate"/>.</summary>
    public static bool RequiresScheduledDate(this Board board) =>
        board is Board.Waiting or Board.Calendar;

    public static string DisplayName(this Board board) => board switch
    {
        Board.Inbox => "Inbox",
        Board.NextActions => "Next Actions",
        Board.Waiting => "Waiting",
        Board.Calendar => "Calendar",
        Board.Someday => "Someday",
        _ => board.ToString()
    };
}
