using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Osmosis.Api.Data;

/// <summary>The same model on PostgreSQL. A separate type lets each database have its own migrations.</summary>
public class PostgresDbContext(DbContextOptions<PostgresDbContext> options) : AppDbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // PostgreSQL has no NOCASE collation; citext gives the same case-insensitive uniqueness.
        modelBuilder.HasPostgresExtension("citext");
        foreach (var property in modelBuilder.Model.GetEntityTypes().SelectMany(e => e.GetProperties()))
        {
            if (property.GetCollation() == CaseInsensitive)
            {
                property.SetCollation(null);
                property.SetColumnType("citext");
            }
        }
    }
}

/// <summary>Used only by <c>dotnet ef</c>. Without it, the PostgreSQL factory below would be picked for both.</summary>
public class SqliteDesignTimeFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite("Data Source=design-time.db").Options);
}

/// <summary>Used only by <c>dotnet ef</c>; adding a migration never connects.</summary>
public class PostgresDesignTimeFactory : IDesignTimeDbContextFactory<PostgresDbContext>
{
    public PostgresDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<PostgresDbContext>().UseNpgsql("Host=localhost").Options);
}
