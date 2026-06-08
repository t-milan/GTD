using System.Collections.ObjectModel;
using System.ComponentModel.DataAnnotations;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GTD.Models;

namespace GTD.ViewModels;

/// <summary>
/// Backs the metadata editor dialog. It is a passive staging buffer: it gathers the user's
/// edits and validates the title, but the shell applies the changes (and creates any new
/// projects) on save so this view-model stays free of services.
/// </summary>
public sealed partial class EditItemViewModel : ObservableValidator
{
    public EditItemViewModel(
        string windowTitle,
        TodoItem source,
        IEnumerable<ProjectViewModel> allProjects,
        IReadOnlyCollection<ProjectViewModel> selectedProjects)
    {
        WindowTitle = windowTitle;
        title = source.Title;
        comment = source.Comment;
        scheduledDate = source.ScheduledDate;
        dueDate = source.DueDate;
        responsiblePerson = source.ResponsiblePerson;
        contexts = source.Contexts;

        Projects = new ObservableCollection<ProjectSelectionViewModel>(
            allProjects.Select(p => new ProjectSelectionViewModel(p, selectedProjects.Contains(p))));

        // Surface whether a scheduled date is mandatory for the destination board.
        ScheduledDateRequired = source.Board.RequiresScheduledDate();
        ScheduledDateLabel = source.Board == Board.Calendar ? "Calendar date" : "Reminder date";
    }

    public string WindowTitle { get; }

    public string ScheduledDateLabel { get; }

    public bool ScheduledDateRequired { get; }

    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Required(AllowEmptyStrings = false, ErrorMessage = "A title is required.")]
    private string? title;

    [ObservableProperty]
    private string? comment;

    [ObservableProperty]
    private DateTime? scheduledDate;

    [ObservableProperty]
    private DateTime? dueDate;

    [ObservableProperty]
    private string? responsiblePerson;

    [ObservableProperty]
    private string? contexts;

    public ObservableCollection<ProjectSelectionViewModel> Projects { get; }

    [ObservableProperty]
    private string? newProjectName;

    /// <summary>True once the dialog passed validation and the user chose to save.</summary>
    public bool Confirmed { get; private set; }

    [RelayCommand]
    private void AddNewProject()
    {
        var name = (NewProjectName ?? string.Empty).Trim();
        if (name.Length == 0)
        {
            return;
        }

        var exists = Projects.Any(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        if (!exists)
        {
            Projects.Add(new ProjectSelectionViewModel(name));
        }

        NewProjectName = null;
    }

    /// <summary>Validates and, if valid, marks the dialog as confirmed so it can close.</summary>
    /// <returns>True when the dialog may close.</returns>
    public bool TrySave()
    {
        ValidateAllProperties();
        if (HasErrors)
        {
            return false;
        }

        if (ScheduledDateRequired && ScheduledDate is null)
        {
            return false;
        }

        Confirmed = true;
        return true;
    }
}
