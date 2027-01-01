using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Security.Claims;
using System.Text;
using CsvHelper;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MimeKit;
using Osmosis.Api.Audit;
using Osmosis.Api.Auth;
using Osmosis.Api.Data;
using Osmosis.Api.Email;

namespace Osmosis.Api.Endpoints;

public static class UserCsvEndpoints
{
    private const int MaxRows = 500;
    private const int MaxBytes = 1_000_000;
    private static readonly EmailAddressAttribute EmailFormat = new();

    public static void MapUserCsvEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/users");
        group.MapGet("/export", ExportAsync).RequireAuthorization(Permissions.UsersView);
        group.MapPost("/import", ImportAsync)
            .RequireAuthorization(Permissions.UsersManage)
            .WithMetadata(new RequestSizeLimitAttribute(MaxBytes));
    }

    private static async Task<FileContentHttpResult> ExportAsync(
        AppDbContext db,
        CompanyClock clock,
        CancellationToken ct,
        string? search = null,
        Guid? roleId = null,
        Guid? departmentId = null,
        bool? isActive = null)
    {
        var users = await db.Users.AsNoTracking().Filter(search, roleId, departmentId, isActive)
            .OrderBy(u => u.Email).ToListAsync(ct);

        using var buffer = new MemoryStream();
        await using (var csv = CsvWriter.Create(buffer, new CsvWriterOptions
        {
            // Excel needs the byte order mark to read Thai text as UTF-8.
            WriteByteOrderMark = true,
            // Stops a spreadsheet from running a name such as "=cmd()" as a formula.
            Injection = CsvInjection.Escape,
        }, leaveOpen: true))
        {
            csv.WriteRecord("email", "name", "role", "department", "status", "created_at", "last_login_at");
            foreach (var user in users)
            {
                csv.WriteRecord(
                    user.Email,
                    user.Name,
                    user.Role.Name,
                    user.Department?.Name ?? "",
                    user.IsActive ? "active" : "inactive",
                    user.CreatedAt.ToString("u", CultureInfo.InvariantCulture),
                    user.LastLoginAt?.ToString("u", CultureInfo.InvariantCulture) ?? "");
            }
        }
        return TypedResults.File(buffer.ToArray(), "text/csv; charset=utf-8", $"users-{clock.Today:yyyy-MM-dd}.csv");
    }

    /// <summary>Creates every user in the file and invites them by email, or creates none and explains why.</summary>
    private static async Task<Results<Ok<ImportResponse>, ProblemHttpResult>> ImportAsync(
        HttpRequest request,
        ClaimsPrincipal principal,
        AppDbContext db,
        AccountLinks links,
        AuditLog audit,
        TimeProvider clock,
        CancellationToken ct)
    {
        if (!links.CanSend)
        {
            return Problems.EmailNotConfigured();
        }

        List<ImportRow>? rows;
        try
        {
            rows = await ReadAsync(request.Body, ct);
        }
        catch (DecoderFallbackException)
        {
            return InvalidFile("Save the file as CSV UTF-8 and try again.");
        }
        catch (CsvFormatException)
        {
            return InvalidFile("This is not a valid CSV file.");
        }
        if (rows is null)
        {
            return InvalidFile("The first line must contain the columns email, name and role.");
        }
        if (rows.Count is 0 or > MaxRows)
        {
            return InvalidFile("The file must contain between 1 and 500 users.");
        }

        var roles = (await db.Roles.ToListAsync(ct)).ToDictionary(r => r.Name, StringComparer.OrdinalIgnoreCase);
        var departments = (await db.Departments.ToListAsync(ct))
            .ToDictionary(d => d.Name, StringComparer.OrdinalIgnoreCase);
        var emails = rows.Select(r => r.Email).ToHashSet();
        var taken = (await db.Users.Where(u => emails.Contains(u.Email)).Select(u => u.Email).ToListAsync(ct)).ToHashSet();
        var errors = new List<ImportError>();
        var invites = new List<MimeMessage>();
        foreach (var row in rows)
        {
            var role = roles.GetValueOrDefault(row.Role);
            var department = departments.GetValueOrDefault(row.Department);
            var error = row switch
            {
                { Email.Length: 0 or > 254 } => "Email address is not valid.",
                _ when !EmailFormat.IsValid(row.Email) => "Email address is not valid.",
                { Name.Length: 0 or > 100 } => "Name must be between 1 and 100 characters.",
                _ when role is null => "Role does not exist.",
                _ when !principal.HoldsAll(role.EffectivePermissions) => "This requires permissions you do not have.",
                _ when department is null && row.Department.Length > 0 => "Department does not exist.",
                _ when !principal.CanAddMembersTo(department) => "This requires permissions you do not have.",
                _ when !taken.Add(row.Email) => "Email is already in use.",
                _ => null,
            };
            if (error is not null)
            {
                errors.Add(new ImportError(row.Line, error));
                continue;
            }

            var user = new User
            {
                Email = row.Email,
                Name = row.Name,
                Role = role!,
                Department = department,
                CreatedAt = clock.GetUtcNow().UtcDateTime,
            };
            db.Users.Add(user);
            audit.Add(AuditActions.UserCreated, user, $"role: {role!.Name}; imported");
            invites.Add(await links.PrepareInviteAsync(user, ct));
        }

        if (errors.Count > 0)
        {
            return TypedResults.Problem(
                title: "Nothing was imported. Fix these rows and try again.",
                statusCode: StatusCodes.Status400BadRequest,
                extensions: new Dictionary<string, object?> { ["rows"] = errors });
        }
        if (!await db.TrySaveUniqueAsync(ct))
        {
            return Problems.Conflict("Email is already in use.");
        }
        invites.ForEach(links.Send);
        return TypedResults.Ok(new ImportResponse(rows.Count));
    }

    /// <summary>Returns null when a required column is missing.</summary>
    private static async Task<List<ImportRow>?> ReadAsync(Stream body, CancellationToken ct)
    {
        using var reader = new StreamReader(body, new UTF8Encoding(false, throwOnInvalidBytes: true));
        await using var csv = CsvReader.Create(reader, new CsvReaderOptions
        {
            TrimWhitespace = true,
            TrackLineNumbers = true,
        });

        await csv.ReadHeaderAsync(ct);
        var headers = csv.Headers.Select(h => h.Trim().ToLowerInvariant()).ToList();
        var (email, name, role) = (headers.IndexOf("email"), headers.IndexOf("name"), headers.IndexOf("role"));
        if (email < 0 || name < 0 || role < 0)
        {
            return null;
        }

        var department = headers.IndexOf("department");
        var rows = new List<ImportRow>();
        while (rows.Count <= MaxRows && await csv.ReadAsync(ct))
        {
            rows.Add(new ImportRow(
                csv.LineNumber,
                User.NormalizeEmail(csv[email].ToString()),
                csv[name].ToString().Trim(),
                csv[role].ToString().Trim(),
                department < 0 ? "" : csv[department].ToString().Trim()));
        }
        return rows;
    }

    private static ProblemHttpResult InvalidFile(string title) =>
        TypedResults.Problem(title: title, statusCode: StatusCodes.Status400BadRequest);

    private record ImportRow(long Line, string Email, string Name, string Role, string Department);
}
