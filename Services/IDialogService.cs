using GTD.ViewModels;

namespace GTD.Services;

/// <summary>
/// Shows modal dialogs on behalf of view-models without exposing WPF window types to them.
/// </summary>
public interface IDialogService
{
    /// <summary>Shows the metadata editor. Returns true if the user clicked Save.</summary>
    bool ShowEditItem(EditItemViewModel viewModel);

    /// <summary>
    /// Shows the date/reminder prompt used when an item enters Waiting or Calendar.
    /// Returns true if the user confirmed (a date is mandatory to confirm).
    /// </summary>
    bool ShowDateReminder(DateReminderViewModel viewModel);

    /// <summary>Simple informational popup.</summary>
    void ShowMessage(string title, string message);

    /// <summary>OK/Cancel confirmation. Returns true for OK.</summary>
    bool Confirm(string title, string message);
}
