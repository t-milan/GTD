using GTD.Models;

namespace GTD.Services;

/// <summary>
/// Owns the application's data. Backed by a single long-lived EF Core context (the dataset
/// is small and single-user, all access on the UI thread), so mutating the entities handed
/// out by <see cref="Load"/> and then calling <see cref="SaveChanges"/> persists the edits.
/// </summary>
public interface IGtdDataService
{
    /// <summary>Applies pending migrations / creates the database file.</summary>
    void Initialize();

    /// <summary>Loads all non-archived items and all projects (with their links).</summary>
    (IReadOnlyList<TodoItem> Items, IReadOnlyList<Project> Projects) Load();

    void AddItem(TodoItem item);

    void AddProject(Project project);

    void RemoveProject(Project project);

    /// <summary>True if a project with this name already exists (case-insensitive),
    /// optionally ignoring the project with <paramref name="excludingId"/>.</summary>
    bool ProjectNameExists(string name, int? excludingId = null);

    void SaveChanges();
}
