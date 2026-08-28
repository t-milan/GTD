using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GTD.Models;

namespace GTD.ViewModels;

/// <summary>
/// Wraps a <see cref="Project"/> entity. Card chips bind to the shared instance, so a rename
/// here propagates to every item that references the project.
/// </summary>
public sealed partial class ProjectViewModel : ObservableObject
{
    private readonly Project model;
    private readonly IShellCoordinator coordinator;

    public ProjectViewModel(Project model, IShellCoordinator coordinator)
    {
        this.model = model;
        this.coordinator = coordinator;
    }

    public Project Model => model;

    public int Id => model.Id;

    public string Name
    {
        get => model.Name;
        private set
        {
            if (SetProperty(model.Name, value, model, (m, v) => m.Name = v))
            {
                OnPropertyChanged(nameof(DisplayName));
            }
        }
    }

    /// <summary>Applies a validated rename. Only called by the coordinator after the uniqueness check.</summary>
    public void ApplyName(string name) => Name = name;

    public string DisplayName => model.Name;

    /// <summary>True when the project has no active tasks left (highlights red).</summary>
    [ObservableProperty]
    private bool isHanging;

    /// <summary>True while the boards are filtered to this project's cards (highlights blue).</summary>
    [ObservableProperty]
    private bool isFilterActive;

    [RelayCommand]
    private void ToggleFilter() => coordinator.ToggleProjectFilter(this);

    // --- Inline rename state ---

    [ObservableProperty]
    private bool isEditing;

    [ObservableProperty]
    private string editingName = string.Empty;

    [RelayCommand]
    private void BeginEdit()
    {
        EditingName = Name;
        IsEditing = true;
    }

    [RelayCommand]
    private void CommitEdit()
    {
        if (!IsEditing)
        {
            return;
        }

        var newName = (EditingName ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(newName) || newName == Name)
        {
            IsEditing = false;
            return;
        }

        if (coordinator.RenameProject(this, newName))
        {
            IsEditing = false;
        }
        // On failure the coordinator surfaces a message and editing stays open.
    }

    [RelayCommand]
    private void CancelEdit() => IsEditing = false;

    [RelayCommand]
    private void Delete() => coordinator.DeleteProject(this);
}
