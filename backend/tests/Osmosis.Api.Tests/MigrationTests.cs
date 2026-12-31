using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Osmosis.Api.Data;

namespace Osmosis.Api.Tests;

public sealed class MigrationTests
{
    [Fact]
    public async Task AddingRoles_KeepsExistingUsersAndTheirAccess()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options);
        await db.GetService<IMigrator>().MigrateAsync("InitialCreate");
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO Users (Id, Email, Name, PasswordHash, Role, IsActive, SecurityStamp, CreatedAt) VALUES
            ('11111111-1111-1111-1111-111111111111', 'a@x.co', 'A', 'hash-a', 'Admin', 1, 's', '2026-01-01'),
            ('22222222-2222-2222-2222-222222222222', 'b@x.co', 'B', 'hash-b', 'User', 0, 's', '2026-01-01')
            """);

        await db.Database.MigrateAsync();

        var users = await db.Users.OrderBy(u => u.Email).ToListAsync();
        Assert.Equal([("hash-a", Role.AdminId), ("hash-b", Role.UserId)], users.Select(u => (u.PasswordHash, u.Role.Id)));
        Assert.Equal([true, false], users.Select(u => u.IsActive));
    }
}
