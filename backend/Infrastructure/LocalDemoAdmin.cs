using System.Net;
using Coworking.Api.Domain;
using Microsoft.AspNetCore.Identity;

namespace Coworking.Api.Infrastructure;

internal static class LocalDemoAdmin
{
    public const string Id = "local-demo-admin";
    public const string Login = "admin";
    private const string Email = "admin@coworking.test";

    public static bool CanSignIn(HttpContext context, IHostEnvironment environment)
    {
        var host = context.Request.Host.Host.Trim('[', ']');
        var loopbackHost = host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
            || IPAddress.TryParse(host, out var address) && IsLoopback(address);
        return environment.IsDevelopment() && loopbackHost && IsLoopback(context.Connection.RemoteIpAddress);
    }

    private static bool IsLoopback(IPAddress? address) => address is not null
        && IPAddress.IsLoopback(address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address);

    public static async Task CreateAsync(IServiceProvider services, string password)
    {
        var users = services.GetRequiredService<UserManager<ApplicationUser>>();
        var db = services.GetRequiredService<CoworkingDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync();
        if (await users.FindByIdAsync(Id) is not null)
            throw new InvalidOperationException("The local demo admin already exists.");
        if (await users.FindByNameAsync(Login) is not null || await users.FindByEmailAsync(Email) is not null)
            throw new InvalidOperationException("The demo login or email is already in use.");

        var admin = new ApplicationUser
        {
            Id = Id, UserName = Login, Email = Email, DisplayName = "Администратор",
        };
        // This explicitly provisioned local fixture uses its own password. Public registration still uses Identity's policy.
        admin.PasswordHash = users.PasswordHasher.HashPassword(admin, password);
        EnsureSucceeded(await users.CreateAsync(admin));
        EnsureSucceeded(await users.AddToRoleAsync(admin, "Admin"));
        await transaction.CommitAsync();
    }

    private static void EnsureSucceeded(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException(string.Join(" ", result.Errors.Select(error => error.Description)));
    }
}
