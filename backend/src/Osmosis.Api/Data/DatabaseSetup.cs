using Microsoft.EntityFrameworkCore;

namespace Osmosis.Api.Data;

public static class DatabaseSetup
{
    public static IServiceCollection AddDatabase(this IServiceCollection services, IConfiguration config)
    {
        var connection = config.GetConnectionString("Default");
        return config["Database:Provider"] switch
        {
            "Postgres" => services.AddDbContext<AppDbContext, PostgresDbContext>(o => o.UseNpgsql(connection)),
            null or "" or "Sqlite" => services.AddDbContext<AppDbContext>(o => o.UseSqlite(connection)),
            var other => throw new InvalidOperationException(
                $"Database:Provider '{other}' is not supported. Use 'Sqlite' or 'Postgres'."),
        };
    }
}
