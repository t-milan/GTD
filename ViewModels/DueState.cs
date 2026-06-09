namespace GTD.ViewModels;

/// <summary>Colour state for a card's due date (independent of which board it sits on).</summary>
public enum DueState
{
    /// <summary>No due date.</summary>
    None,

    /// <summary>Due in the future.</summary>
    Future,

    /// <summary>Due today (amber).</summary>
    Today,

    /// <summary>Past its due date (red).</summary>
    Overdue
}
