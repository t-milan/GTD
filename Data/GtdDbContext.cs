using GTD.Models;
using Microsoft.EntityFrameworkCore;

namespace GTD.Data;

public class GtdDbContext : DbContext
{
    public GtdDbContext(DbContextOptions<GtdDbContext> options) : base(options)
    {
    }

    public DbSet<TodoItem> Items => Set<TodoItem>();

    public DbSet<Project> Projects => Set<Project>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Project>(entity =>
        {
            entity.Property(p => p.Name).IsRequired();
            entity.HasIndex(p => p.Name).IsUnique();
        });

        modelBuilder.Entity<TodoItem>(entity =>
        {
            entity.Property(i => i.Title).IsRequired();

            // Implicit many-to-many: EF Core generates the join table automatically.
            entity.HasMany(i => i.Projects)
                  .WithMany(p => p.Items);
        });
    }
}
