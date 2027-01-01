using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Osmosis.Api;
using Osmosis.Api.Audit;
using Osmosis.Api.Auth;
using Osmosis.Api.Data;
using Osmosis.Api.Email;
using Osmosis.Api.Endpoints;

var builder = WebApplication.CreateBuilder(args);

// Without a configured key, development sessions simply end when the API restarts.
if (builder.Environment.IsDevelopment() && string.IsNullOrEmpty(builder.Configuration["Jwt:Key"]))
{
    builder.Configuration["Jwt:Key"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
}

builder.Services.AddDatabase(builder.Configuration);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<CompanyClock>();
builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddJwtAuth();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<AuditLog>();
builder.Services.AddOptions<EmailOptions>()
    .BindConfiguration("Email")
    .Validate(email => email.IsSecure,
        "Email:Security must be StartTls or SslOnConnect. To send without encryption, name the server in Email:PlaintextHost.")
    .ValidateOnStart();
builder.Services.AddSingleton<IEmailSender, EmailSender>();
builder.Services.AddSingleton<BackgroundJobs>();
builder.Services.AddHostedService(services => services.GetRequiredService<BackgroundJobs>());
builder.Services.AddScoped<AccountLinks>();
builder.Services.AddScoped<TwoFactor>();
builder.Services.AddProblemDetails();
builder.Services.AddValidation();
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.RespectRequiredConstructorParameters = true;
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
});

// Only loopback proxies are trusted by default; list others in TrustedProxies when Nuxt runs on another host.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor;
    foreach (var network in builder.Configuration.GetSection("TrustedProxies").Get<string[]>() ?? [])
    {
        options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
    }
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(AuthEndpoints.LoginRateLimit, context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = context.RequestServices.GetRequiredService<IConfiguration>()
                .GetValue("RateLimiting:LoginPermitsPerMinute", 10),
            Window = TimeSpan.FromMinutes(1),
        }));
});

var app = builder.Build();

app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapAuthEndpoints();
app.MapTwoFactorEndpoints();
app.MapUserEndpoints();
app.MapUserCsvEndpoints();
app.MapDashboardEndpoints();
app.MapRoleEndpoints();
app.MapDepartmentEndpoints();
app.MapTaskEndpoints();
app.MapApprovalEndpoints();
app.MapInventoryEndpoints();
app.MapAuditEndpoints();

await DbInitializer.InitializeAsync(app.Services);
await app.RunAsync();
