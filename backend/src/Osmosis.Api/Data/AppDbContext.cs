using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Npgsql;

namespace Osmosis.Api.Data;

public class AppDbContext : DbContext
{
    protected const string CaseInsensitive = "NOCASE";
    private const int SqliteUniqueConstraint = 2067;

    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    protected AppDbContext(DbContextOptions options) : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<TaskItem> Tasks => Set<TaskItem>();
    public DbSet<ApprovalRequest> Approvals => Set<ApprovalRequest>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();
    public DbSet<AccountToken> AccountTokens => Set<AccountToken>();
    public DbSet<RecoveryCode> RecoveryCodes => Set<RecoveryCode>();

    /// <summary>Saves, returning false when a unique value is already taken.</summary>
    public async Task<bool> TrySaveUniqueAsync(CancellationToken ct)
    {
        try
        {
            await SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is SqliteException { SqliteExtendedErrorCode: SqliteUniqueConstraint }
                or PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return false;
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(user =>
        {
            user.HasIndex(u => u.Email).IsUnique();
            user.Property(u => u.Email).HasMaxLength(254);
            user.Property(u => u.Name).HasMaxLength(100);
            user.Property(u => u.SecurityStamp).HasMaxLength(32);
            user.HasOne(u => u.Role).WithMany().OnDelete(DeleteBehavior.Restrict);
            user.Navigation(u => u.Role).AutoInclude();
            user.HasOne(u => u.Department).WithMany().OnDelete(DeleteBehavior.SetNull);
            user.Navigation(u => u.Department).AutoInclude();
        });

        modelBuilder.Entity<Role>(role =>
        {
            role.HasIndex(r => r.Name).IsUnique();
            role.Property(r => r.Name).HasMaxLength(50).UseCollation(CaseInsensitive);
            role.HasData(
                new Role { Id = Role.AdminId, Name = "Admin", IsSystem = true },
                new Role { Id = Role.UserId, Name = "User" });
        });

        modelBuilder.Entity<Department>(department =>
        {
            department.HasIndex(d => d.Name).IsUnique();
            department.Property(d => d.Name).HasMaxLength(100).UseCollation(CaseInsensitive);
            department.HasOne(d => d.Head).WithMany().OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<TaskItem>(task =>
        {
            task.Property(t => t.Title).HasMaxLength(200);
            task.Property(t => t.Description).HasMaxLength(2000);
            task.Property(t => t.Status).HasConversion<string>().HasMaxLength(20);
            task.HasOne(t => t.Assignee).WithMany().OnDelete(DeleteBehavior.SetNull);
            task.HasOne(t => t.Creator).WithMany().OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<ApprovalRequest>(approval =>
        {
            approval.Property(a => a.Type).HasConversion<string>().HasMaxLength(20);
            // The concurrency token stops two people deciding, or deciding and cancelling, at the same moment.
            approval.Property(a => a.Status).HasConversion<string>().HasMaxLength(20).IsConcurrencyToken();
            approval.Property(a => a.Amount).HasPrecision(12, 2);
            approval.Property(a => a.RequesterName).HasMaxLength(100);
            approval.Property(a => a.DeciderName).HasMaxLength(100);
            approval.Property(a => a.Reason).HasMaxLength(1000);
            approval.Property(a => a.DecisionNote).HasMaxLength(1000);
            approval.HasOne(a => a.Requester).WithMany().OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<Product>(product =>
        {
            product.HasIndex(p => p.Sku).IsUnique();
            product.Property(p => p.Sku).HasMaxLength(50).UseCollation(CaseInsensitive);
            product.Property(p => p.Name).HasMaxLength(200);
            product.Property(p => p.Unit).HasMaxLength(20);
        });

        modelBuilder.Entity<StockMovement>(movement =>
        {
            movement.HasIndex(m => new { m.ProductId, m.At });
            movement.Property(m => m.Note).HasMaxLength(500);
            movement.Property(m => m.UserName).HasMaxLength(100);
            movement.Property(m => m.UserEmail).HasMaxLength(254);
            movement.HasOne<Product>().WithMany().HasForeignKey(m => m.ProductId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AuditEntry>(entry =>
        {
            entry.HasIndex(e => e.At);
            entry.Property(e => e.Action).HasMaxLength(50);
            entry.Property(e => e.ActorEmail).HasMaxLength(254);
            entry.Property(e => e.Target).HasMaxLength(254);
            entry.Property(e => e.IpAddress).HasMaxLength(45);
        });

        modelBuilder.Entity<AccountToken>(token =>
        {
            token.HasKey(t => t.UserId);
            token.HasIndex(t => t.TokenHash).IsUnique();
            token.Property(t => t.TokenHash).HasMaxLength(64);
            token.HasOne(t => t.User).WithOne().HasForeignKey<AccountToken>(t => t.UserId);
        });

        modelBuilder.Entity<RecoveryCode>(code =>
        {
            code.HasKey(c => new { c.UserId, c.CodeHash });
            code.Property(c => c.CodeHash).HasMaxLength(64);
            code.HasOne<User>().WithMany().HasForeignKey(c => c.UserId);
        });
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();

    // SQLite drops DateTimeKind, which would make the API emit timestamps without a "Z" suffix.
    private sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
        value => value,
        value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
