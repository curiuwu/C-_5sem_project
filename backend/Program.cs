using System.Threading.RateLimiting;
using System.Net;
using System.Security.Claims;
using Coworking.Api.Application;
using Coworking.Api.Domain;
using Coworking.Api.Endpoints;
using Coworking.Api.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;

const string createDemoAdminOption = "--create-local-admin";
var createDemoAdmin = args.Contains(createDemoAdminOption, StringComparer.OrdinalIgnoreCase);
var builder = WebApplication.CreateBuilder(args.Where(arg =>
    !arg.Equals(createDemoAdminOption, StringComparison.OrdinalIgnoreCase)).ToArray());
if (createDemoAdmin && !builder.Environment.IsDevelopment())
{
    Console.Error.WriteLine("Local demo accounts can be created only in Development.");
    Environment.ExitCode = 2;
    return;
}
if (string.IsNullOrWhiteSpace(builder.Configuration["urls"])) builder.WebHost.UseUrls("http://127.0.0.1:5080");
var dataProtectionPath = builder.Configuration["DataProtection:KeyPath"] ?? Path.Combine(Path.GetTempPath(), "Coworking.Api", "data-protection-keys");
Directory.CreateDirectory(dataProtectionPath);
builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(dataProtectionPath));
var knownProxy = builder.Configuration["ReverseProxy:KnownAddress"];
if (!string.IsNullOrWhiteSpace(knownProxy) && IPAddress.TryParse(knownProxy, out var knownProxyAddress))
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();
        options.KnownProxies.Add(knownProxyAddress);
    });
builder.Services.AddDbContext<CoworkingDbContext>((services, options) =>
{
    var configuration = services.GetRequiredService<IConfiguration>();
    var environment = services.GetRequiredService<IHostEnvironment>();
    var connection = new SqliteConnectionStringBuilder(configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Connection string DefaultConnection is required."));
    if (!Path.IsPathRooted(connection.DataSource))
    {
        connection.DataSource = Path.Combine(environment.ContentRootPath, connection.DataSource);
        Directory.CreateDirectory(Path.GetDirectoryName(connection.DataSource)!);
    }
    options.UseSqlite(connection.ConnectionString);
});
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.Password.RequiredLength = 10;
    options.Password.RequireUppercase = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireDigit = true;
    options.Password.RequireNonAlphanumeric = false;
    options.Lockout.AllowedForNewUsers = true;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    options.User.RequireUniqueEmail = true;
}).AddEntityFrameworkStores<CoworkingDbContext>().AddDefaultTokenProviders();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = builder.Environment.IsProduction() ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
    options.Events.OnRedirectToLogin = context => { context.Response.StatusCode = StatusCodes.Status401Unauthorized; return Task.CompletedTask; };
    options.Events.OnRedirectToAccessDenied = context => { context.Response.StatusCode = StatusCodes.Status403Forbidden; return Task.CompletedTask; };
    var validateIdentity = options.Events.OnValidatePrincipal;
    options.Events.OnValidatePrincipal = context =>
    {
        if (context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier) == LocalDemoAdmin.Id &&
            !LocalDemoAdmin.CanSignIn(context.HttpContext, builder.Environment))
        {
            context.RejectPrincipal();
            return Task.CompletedTask;
        }
        return validateIdentity(context);
    };
});
builder.Services.AddAntiforgery(options => { options.HeaderName = "X-CSRF-TOKEN"; options.Cookie.SameSite = SameSiteMode.Lax; options.Cookie.SecurePolicy = builder.Environment.IsProduction() ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest; });
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("Staff", policy => { policy.RequireAuthenticatedUser(); policy.AddRequirements(new CurrentRoleRequirement("Moderator", "Admin")); });
    options.AddPolicy("Admin", policy => { policy.RequireAuthenticatedUser(); policy.AddRequirements(new CurrentRoleRequirement("Admin")); });
});
builder.Services.AddScoped<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, CurrentRoleHandler>();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0, AutoReplenishment = true }));
});
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<BookingService>();
builder.Services.AddProblemDetails();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddOpenApi();
builder.Services.AddSwaggerGen();

var app = builder.Build();
app.UseExceptionHandler(exceptionApp => exceptionApp.Run(async context =>
{
    var error = context.Features.Get<IExceptionHandlerFeature>()?.Error;
    if (error is BookingRuleException bookingError)
    {
        context.Response.StatusCode = bookingError.Status;
        await Results.Problem(bookingError.Message, statusCode: bookingError.Status).ExecuteAsync(context);
        return;
    }
    var logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("UnhandledException");
    logger.LogError(error, "Unhandled API exception");
    await Results.Problem("Внутренняя ошибка сервера.", statusCode: 500).ExecuteAsync(context);
}));
if (!string.IsNullOrWhiteSpace(knownProxy)) app.UseForwardedHeaders();
app.UseStatusCodePages();
app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();
var grantAdminEmail = ReadOption(args, "--grant-admin");
if (args.Contains("--grant-admin", StringComparer.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(grantAdminEmail))
{
    Console.Error.WriteLine("Usage: --grant-admin <email>");
    Environment.ExitCode = 2;
    return;
}
if (app.Environment.IsDevelopment() || args.Contains("--migrate", StringComparer.OrdinalIgnoreCase))
{
    app.MapOpenApi();
    app.UseSwagger();
    app.UseSwaggerUI();
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<CoworkingDbContext>();
    await db.Database.MigrateAsync();
    await EnsureRolesAsync(scope.ServiceProvider);
    if (createDemoAdmin)
    {
        var password = Console.ReadLine();
        if (string.IsNullOrEmpty(password))
        {
            Console.Error.WriteLine("Pass the local demo password on stdin.");
            Environment.ExitCode = 2;
            return;
        }
        try
        {
            await LocalDemoAdmin.CreateAsync(scope.ServiceProvider, password);
            Console.WriteLine("Local demo administrator created.");
        }
        catch (InvalidOperationException error)
        {
            Console.Error.WriteLine(error.Message);
            Environment.ExitCode = 3;
        }
        return;
    }
    await DatabaseSeeder.SeedAsync(db);
}
else if (grantAdminEmail is not null)
{
    await using var scope = app.Services.CreateAsyncScope();
    await EnsureRolesAsync(scope.ServiceProvider);
}
if (grantAdminEmail is not null)
{
    await using var scope = app.Services.CreateAsyncScope();
    var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
    var db = scope.ServiceProvider.GetRequiredService<CoworkingDbContext>();
    await using var transaction = await db.Database.BeginTransactionAsync();
    var user = await users.FindByEmailAsync(grantAdminEmail);
    if (user is null)
    {
        Console.Error.WriteLine("User not found.");
        Environment.ExitCode = 3;
        return;
    }
    var existing = await users.GetRolesAsync(user);
    if (existing.Contains("Admin", StringComparer.Ordinal))
    {
        await transaction.CommitAsync();
        Console.WriteLine($"User {grantAdminEmail} is already an Admin.");
        return;
    }
    if (existing.Count > 0)
    {
        var removed = await users.RemoveFromRolesAsync(user, existing);
        if (!removed.Succeeded)
        {
            Console.Error.WriteLine(string.Join(Environment.NewLine, removed.Errors.Select(x => x.Description)));
            Environment.ExitCode = 4;
            return;
        }
    }
    var result = await users.AddToRoleAsync(user, "Admin");
    if (!result.Succeeded)
    {
        Console.Error.WriteLine(string.Join(Environment.NewLine, result.Errors.Select(x => x.Description)));
        Environment.ExitCode = 4;
        return;
    }
    await transaction.CommitAsync();
    Console.WriteLine($"User {grantAdminEmail} was granted the Admin role.");
    return;
}
if (args.Contains("--migrate", StringComparer.OrdinalIgnoreCase)) return;
app.MapCoworkingApi();
app.MapFallback(async context =>
{
    if (context.Request.Path.StartsWithSegments("/api"))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }
    await context.Response.SendFileAsync(Path.Combine(app.Environment.WebRootPath ?? "wwwroot", "index.html"));
});
app.Run();

static async Task EnsureRolesAsync(IServiceProvider services)
{
    var roles = services.GetRequiredService<RoleManager<IdentityRole>>();
    foreach (var role in new[] { "Client", "Moderator", "Admin" })
        if (!await roles.RoleExistsAsync(role))
        {
            var created = await roles.CreateAsync(new IdentityRole(role));
            if (!created.Succeeded) throw new InvalidOperationException($"Unable to create role {role}.");
        }
}

static string? ReadOption(string[] args, string name)
{
    var index = Array.FindIndex(args, x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase));
    return index >= 0 && index + 1 < args.Length ? args[index + 1].Trim() : null;
}

public partial class Program;
