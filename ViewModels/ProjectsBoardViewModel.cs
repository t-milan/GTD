using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace GTD.ViewModels;

/// <summary>
/// The special "Projects" column. Projects are tags, not tasks, so this board does not accept
/// dropped items; it only lists projects and supports add/rename/delete.
/// </summary>
public sealed partial class ProjectsBoardViewModel : ObservableObject
{
    private readonly IShellCoordinator coordinator;

    public ProjectsBoardViewModel(IShellCoordinator coordinator)
    {
        this.coordinator = coordinator;
    }

    public string Title => "Projects";

    public ObservableCollection<ProjectViewModel> Projects { get; } = new();

    [RelayCommand]
    private void AddProject() => coordinator.AddProject();
}
