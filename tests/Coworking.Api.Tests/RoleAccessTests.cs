using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Coworking.Api.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Coworking.Api.Tests;

public sealed class RoleAccessTests : IDisposable
{
    private readonly ApiFactory app = new();
    private const string Password = "TestPassword39";
    private const string Staff = "/api/staff/bookings";
    private const string Admin = "/api/admin/users";

    private HttpClient CreateClient() => app.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("http://localhost"), AllowAutoRedirect = false,
    });

    [Fact]
    public async Task StaffAndAdminApiEnforceRolesForReadsAndWrites()
    {
        using var guest = CreateClient();
        using var customer = CreateClient();
        using var moderator = CreateClient();
        using var admin = CreateClient();
        var customerId = await Register(customer, "customer");
        await Register(moderator, "moderator", "Moderator");
        await Register(admin, "admin", "Admin");

        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.GetAsync(Staff)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.GetAsync(Admin)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync(Staff)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync(Admin)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.PostAsJsonAsync(Staff + "/1/cancel", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await moderator.GetAsync(Admin)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await moderator.PutAsJsonAsync(Admin + "/" + customerId + "/role", new { role = "Moderator" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await moderator.GetAsync(Staff)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync(Staff)).StatusCode);

        var users = await ReadJson(await admin.GetAsync(Admin + "?page=1&pageSize=1"));
        Assert.Single(users.GetProperty("items").EnumerateArray());
        Assert.Equal(3, users.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task AdminCanChangeOnlyClientAndModeratorAndExistingSessionLosesAccess()
    {
        using var customer = CreateClient();
        using var admin = CreateClient();
        using var otherAdmin = CreateClient();
        var customerId = await Register(customer, "customer");
        var adminId = await Register(admin, "admin", "Admin");
        var otherAdminId = await Register(otherAdmin, "other-admin", "Admin");

        Task<HttpResponseMessage> SetRole(string id, string role) =>
            admin.PutAsJsonAsync(Admin + "/" + id + "/role", new { role });

        Assert.Equal(HttpStatusCode.BadRequest, (await SetRole(customerId, "Admin")).StatusCode);
        foreach (var target in new[] { adminId, otherAdminId })
            Assert.False((await SetRole(target, "Client")).IsSuccessStatusCode);

        admin.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        Assert.Equal(HttpStatusCode.BadRequest, (await SetRole(customerId, "Moderator")).StatusCode);
        await RefreshCsrf(admin);

        Assert.Equal("Moderator", (await ReadJson(await SetRole(customerId, "Moderator"))).GetProperty("role").GetString());
        Assert.Equal(HttpStatusCode.OK, (await customer.GetAsync(Staff)).StatusCode);
        Assert.Equal("Moderator", (await ReadJson(await customer.GetAsync("/api/auth/me"))).GetProperty("role").GetString());

        Assert.Equal("Client", (await ReadJson(await SetRole(customerId, "Client"))).GetProperty("role").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync(Staff)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.PostAsJsonAsync(Staff + "/1/cancel", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await customer.GetAsync("/api/bookings/my")).StatusCode);
    }

    [Fact]
    public async Task ModeratorCanCancelFutureBookingButNotStartedBookingOrUseOwnerRoute()
    {
        using var customer = CreateClient();
        using var moderator = CreateClient();
        await Register(customer, "customer");
        await Register(moderator, "moderator", "Moderator");
        var catalog = await ReadJson(await customer.GetAsync("/api/spaces"));
        var resource = catalog.GetProperty("items")[0].GetProperty("resources")[0].GetProperty("id").GetInt32();
        var tomorrow = app.Clock.Now.ToOffset(TimeSpan.FromHours(3)).Date.AddDays(1);
        var start = new DateTimeOffset(tomorrow.AddHours(11), TimeSpan.FromHours(3));
        var request = new { resourceId = resource, startUtc = start, endUtc = start.AddHours(1) };
        var booking = await ReadJson(await customer.PostAsJsonAsync("/api/bookings", request));
        var id = booking.GetProperty("id").GetInt32();

        var staffPage = await ReadJson(await moderator.GetAsync(Staff));
        Assert.Equal("customer", staffPage.GetProperty("items")[0].GetProperty("customerName").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await moderator.GetAsync($"/api/bookings/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await moderator.PostAsJsonAsync($"/api/bookings/{id}/cancel", new { })).StatusCode);
        var cancelled = await ReadJson(await moderator.PostAsJsonAsync($"{Staff}/{id}/cancel", new { }));
        Assert.Equal("Cancelled", cancelled.GetProperty("status").GetString());

        var replacement = await ReadJson(await customer.PostAsJsonAsync("/api/bookings", request));
        app.Clock.Now = start.AddMinutes(1);
        var replacementId = replacement.GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.Conflict,
            (await moderator.PostAsJsonAsync($"{Staff}/{replacementId}/cancel", new { })).StatusCode);
    }

    private async Task<string> Register(HttpClient client, string label, string? staffRole = null)
    {
        var email = $"{label}-{Guid.NewGuid():N}@example.test";
        await RefreshCsrf(client);
        var registered = await ReadJson(await client.PostAsJsonAsync("/api/auth/register",
            new { email, password = Password, displayName = label, role = "Admin" }));
        Assert.Equal("Client", registered.GetProperty("role").GetString());
        var id = registered.GetProperty("id").GetString()!;
        await RefreshCsrf(client);
        if (staffRole is null) return id;

        using (var scope = app.Services.CreateScope())
        {
            var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var account = (await manager.FindByIdAsync(id))!;
            Assert.True((await manager.RemoveFromRoleAsync(account, "Client")).Succeeded);
            Assert.True((await manager.AddToRoleAsync(account, staffRole)).Succeeded);
        }
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/auth/logout", new { })).StatusCode);
        await RefreshCsrf(client);
        var loggedIn = await ReadJson(await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password }));
        Assert.Equal(staffRole, loggedIn.GetProperty("role").GetString());
        await RefreshCsrf(client);
        return id;
    }

    private static async Task RefreshCsrf(HttpClient client)
    {
        var data = await ReadJson(await client.GetAsync("/api/auth/csrf"));
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", data.GetProperty("token").GetString());
    }

    private static async Task<JsonElement> ReadJson(HttpResponseMessage response)
    {
        using (response)
        {
            var body = await response.Content.ReadAsStringAsync();
            Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {body}");
            using var document = JsonDocument.Parse(body);
            return document.RootElement.Clone();
        }
    }

    public void Dispose() => app.Dispose();
}
