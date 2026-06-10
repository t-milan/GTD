namespace GTD.ViewModels;

/// <summary>
/// Drives the date-based colour highlighting of a card. The meaning depends on the board:
/// Calendar uses <see cref="Today"/>/<see cref="Future"/>/<see cref="Overdue"/>; on every
/// other board the scheduled date is a reminder and uses
/// <see cref="ReminderToday"/>/<see cref="Overdue"/>.
/// </summary>
public enum DateState
{
    /// <summary>No date-based highlight.</summary>
    Normal,

    /// <summary>Calendar item scheduled for today (blue).</summary>
    Today,

    /// <summary>Calendar item scheduled in the future (gray).</summary>
    Future,

    /// <summary>Reminder date is today (orange).</summary>
    ReminderToday,

    /// <summary>Past its scheduled/reminder date and not done (red).</summary>
    Overdue
}
