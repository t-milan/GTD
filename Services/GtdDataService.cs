using GTD.Data;
using GTD.Models;
using Microsoft.EntityFrameworkCore;

namespace GTD.Services;

public sealed class GtdDataService : IGtdDataService
{
    private readonly GtdDbContext db;

    public GtdDataService(GtdDbContext db)
    {
        this.db = db;
    }

    public void Initialize()
    {
        db.Database.Migrate();
    }

    public (IReadOnlyList<TodoItem> Items, IReadOnlyList<Project> Projects) Load()
    {
        // Archived (checked-off) items are hidden from the user entirely for now.
        var items = db.Items
            .Include(i => i.Projects)
            .Where(i => !i.IsArchived)
            .ToList();

        var projects = db.Projects
            .Include(p => p.Items)
            .OrderBy(p => p.SortOrder)
            .ToList();

        return (items, projects);
    }

    public void AddItem(TodoItem item) => db.Items.Add(item);

    public void AddProject(Project project) => db.Projects.Add(project);

    public void RemoveProject(Project project) => db.Projects.Remove(project);

    public bool ProjectNameExists(string name, int? excludingId = null) =>
        db.Projects.Any(p =>
            p.Id != (excludingId ?? 0) &&
            EF.Functions.Like(p.Name, name));

    public void SaveChanges() => db.SaveChanges();
}
