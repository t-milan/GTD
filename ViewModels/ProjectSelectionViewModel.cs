using CommunityToolkit.Mvvm.ComponentModel;

namespace GTD.ViewModels;

/// <summary>
/// A selectable project row inside the edit dialog. Wraps either an existing project or a
/// not-yet-created one typed in by the user.
/// </summary>
public sealed partial class ProjectSelectionViewModel : ObservableObject
{
    public ProjectSelectionViewModel(ProjectViewModel existing, bool isSelected)
    {
        Existing = existing;
        Name = existing.Name;
        IsSelected = isSelected;
    }

    public ProjectSelectionViewModel(string newName)
    {
        Name = newName;
        IsSelected = true;
    }

    /// <summary>The backing project, or null if this is a new project to be created on save.</summary>
    public ProjectViewModel? Existing { get; }

    public bool IsNew => Existing is null;

    public string Name { get; }

    [ObservableProperty]
    private bool isSelected;
}
