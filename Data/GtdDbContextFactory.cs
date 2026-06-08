using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace GTD.Data;

/// <summary>
/// Used by the EF Core tools (e.g. <c>dotnet ef migrations add</c>) at design time so the
/// CLI can build a context without spinning up the full application host.
/// </summary>
public class GtdDbContextFactory : IDesignTimeDbContextFactory<GtdDbContext>
{
    public GtdDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<GtdDbContext>()
            .UseSqlite(AppPaths.ConnectionString)
            .Options;

        return new GtdDbContext(options);
    }
}
