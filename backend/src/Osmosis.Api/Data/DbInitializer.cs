using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Osmosis.Api.Data;

public static class DbInitializer
{
    public static async Task InitializeAsync(IServiceProvider rootServices)
    {
        await using var scope = rootServices.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync();

        if (await db.Users.AnyAsync())
        {
            return;
        }

        var config = services.GetRequiredService<IConfiguration>();
        var logger = services.GetRequiredService<ILogger<AppDbContext>>();
        var email = User.NormalizeEmail(config["Seed:AdminEmail"] ?? "admin@osmosis.local");
        var password = config["Seed:AdminPassword"];

        if (string.IsNullOrEmpty(password))
        {
            if (!services.GetRequiredService<IHostEnvironment>().IsDevelopment())
            {
                throw new InvalidOperationException(
                    "Seed:AdminPassword must be configured to create the first administrator.");
            }

            password = Convert.ToHexString(RandomNumberGenerator.GetBytes(8));
            logger.LogWarning(
                "Created development administrator {Email} with password {Password} (shown only once)",
                email, password);
        }

        var admin = new User
        {
            Email = email,
            Name = "Administrator",
            RoleId = Role.AdminId,
            CreatedAt = services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime,
        };
        admin.PasswordHash = services.GetRequiredService<IPasswordHasher<User>>().HashPassword(admin, password);
        db.Users.Add(admin);
        await db.SaveChangesAsync();
    }
}
