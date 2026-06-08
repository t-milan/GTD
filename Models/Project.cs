namespace GTD.Models;

/// <summary>
/// A project is essentially a tag that todo items can be associated with. Projects are
/// shown on their own "board" but are never treated as tasks.
/// </summary>
public class Project
{
    public int Id { get; set; }

    /// <summary>Unique, user-visible name. Renaming propagates to all associated items.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Manual ordering within the Projects list.</summary>
    public int SortOrder { get; set; }

    public ICollection<TodoItem> Items { get; set; } = new List<TodoItem>();
}
