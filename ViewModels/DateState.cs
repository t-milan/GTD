namespace GTD.ViewModels;

/// <summary>
/// Drives the date-based colour highlighting of a card. The meaning depends on the board:
/// Waiting only ever uses <see cref="Overdue"/>; Calendar uses all four.
/// </summary>
public enum DateState
{
    /// <summary>No date-based highlight.</summary>
    Normal,

    /// <summary>Calendar item scheduled for today (blue).</summary>
    Today,

    /// <summary>Calendar item scheduled in the future (gray).</summary>
    Future,

    /// <summary>Past its scheduled/reminder date and not done (red).</summary>
    Overdue
}
