using System.ComponentModel.DataAnnotations;
using CommunityToolkit.Mvvm.ComponentModel;
using GTD.Models;

namespace GTD.ViewModels;

/// <summary>
/// The small prompt shown when an item enters Waiting or Calendar. A date is mandatory; the
/// responsible-person field only appears for Waiting.
/// </summary>
public sealed partial class DateReminderViewModel : ObservableValidator
{
    public DateReminderViewModel(Board board, DateTime? initialDate, string? initialResponsible)
    {
        ShowResponsiblePerson = board == Board.Waiting;
        DateLabel = board == Board.Calendar ? "Calendar date" : "Reminder date";
        WindowTitle = board == Board.Calendar ? "Set calendar date" : "Set reminder";
        date = initialDate ?? DateTime.Today;
        responsiblePerson = initialResponsible;
    }

    public string WindowTitle { get; }

    public string DateLabel { get; }

    public bool ShowResponsiblePerson { get; }

    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Required(ErrorMessage = "A date is required.")]
    private DateTime? date;

    [ObservableProperty]
    private string? responsiblePerson;

    public bool Confirmed { get; private set; }

    public bool TryConfirm()
    {
        ValidateAllProperties();
        if (HasErrors)
        {
            return false;
        }

        Confirmed = true;
        return true;
    }
}
