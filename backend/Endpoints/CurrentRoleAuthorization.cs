using System.Security.Claims;
using Coworking.Api.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;

namespace Coworking.Api.Endpoints;

public sealed class CurrentRoleRequirement(params string[] roles) : IAuthorizationRequirement
{
    public IReadOnlySet<string> Roles { get; } = new HashSet<string>(roles, StringComparer.Ordinal);
}

public sealed class CurrentRoleHandler(UserManager<ApplicationUser> users) : AuthorizationHandler<CurrentRoleRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, CurrentRoleRequirement requirement)
    {
        var id = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (id is null) return;
        var user = await users.FindByIdAsync(id);
        if (user is null) return;
        foreach (var role in requirement.Roles)
            if (await users.IsInRoleAsync(user, role)) { context.Succeed(requirement); return; }
    }
}
