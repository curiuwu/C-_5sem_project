using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Coworking.Api.Tests;

public sealed class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string database = Path.Combine(Path.GetTempPath(), $"coworking-test-{Guid.NewGuid():N}.db");
    public TestClock Clock { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = $"Data Source={database};Pooling=False;Default Timeout=30",
            ["Logging:LogLevel:Default"] = "Warning"
        }));
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
            foreach (var suffix in new[] { "", "-shm", "-wal" })
                if (File.Exists(database + suffix)) File.Delete(database + suffix);
    }
}

public sealed class TestClock : TimeProvider
{
    public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
    public override DateTimeOffset GetUtcNow() => Now;
}

public sealed class BookingApiTests : IDisposable
{
    private readonly ApiFactory app = new();
    private HttpClient Client() => app.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("http://localhost"), AllowAutoRedirect = false, HandleCookies = true
    });

    private static async Task<JsonElement> Json(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {text}");
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private static async Task Csrf(HttpClient client)
    {
        var token = await Json(await client.GetAsync("/api/auth/csrf"));
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", token.GetProperty("token").GetString());
    }

    private static async Task Register(HttpClient client)
    {
        await Csrf(client);
        var response = await client.PostAsJsonAsync("/api/auth/register", new
        {
            email = $"test-{Guid.NewGuid():N}@example.test", password = "DemoPassword37", displayName = "Тестовый клиент", role = "Admin"
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var user = await Json(response);
        Assert.Equal("Client", user.GetProperty("role").GetString());
        await Csrf(client);
    }

    private static (DateTimeOffset Start, DateTimeOffset End) Interval(int hour = 10, int hours = 1)
    {
        var tomorrow = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(3)).Date.AddDays(1);
        var start = new DateTimeOffset(tomorrow.AddHours(hour), TimeSpan.FromHours(3));
        return (start, start.AddHours(hours));
    }

    private static async Task<int> ResourceId(HttpClient client)
    {
        var data = await Json(await client.GetAsync("/api/spaces"));
        return data.GetProperty("items")[0].GetProperty("resources")[0].GetProperty("id").GetInt32();
    }

    private static object Request(int resourceId, int hour = 10, int hours = 1)
    {
        var (start, end) = Interval(hour, hours);
        return new { resourceId, startUtc = start, endUtc = end };
    }

    [Fact]
    public async Task PublicCatalogAndSettingsUseDatabase()
    {
        using var client = Client();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/health")).StatusCode);
        var settings = await Json(await client.GetAsync("/api/settings"));
        Assert.Equal("Europe/Moscow", settings.GetProperty("timeZone").GetString());
        var data = await Json(await client.GetAsync("/api/spaces?pageSize=1"));
        Assert.Single(data.GetProperty("items").EnumerateArray());
        Assert.True(data.GetProperty("total").GetInt32() >= 3);
        var missing = await Json(await client.GetAsync("/api/spaces?search=definitely-no-such-space"));
        Assert.Equal(0, missing.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task PrivateEndpointsReturn401AndUnknownApiReturns404()
    {
        using var client = Client();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/bookings/my")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/no-such-endpoint")).StatusCode);
    }

    [Fact]
    public async Task MutationRequiresCsrf()
    {
        using var client = Client();
        var response = await client.PostAsJsonAsync("/api/auth/register", new
        {
            email = "csrf@example.test", password = "DemoPassword37", displayName = "Тест"
        });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task SwaggerDescribesBookingAndAuthOperations()
    {
        using var client = Client();
        var document = await Json(await client.GetAsync("/swagger/v1/swagger.json"));
        var paths = document.GetProperty("paths");
        Assert.True(paths.GetProperty("/api/bookings").TryGetProperty("post", out _));
        Assert.True(paths.GetProperty("/api/auth/register").TryGetProperty("post", out _));
    }

    [Theory]
    [InlineData("not-an-email", "DemoPassword37", "Имя")]
    [InlineData("valid@example.test", "short", "Имя")]
    [InlineData("valid@example.test", "DemoPassword37", "")]
    [InlineData("valid@example.test", "DemoPassword37", null)]
    public async Task InvalidRegistrationReturnsValidationError(string email, string password, string? displayName)
    {
        using var client = Client(); await Csrf(client);
        var response = await client.PostAsJsonAsync("/api/auth/register", new { email, password, displayName });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task LoginAfterLogoutRestoresOwnAccount()
    {
        using var client = Client(); await Csrf(client);
        var email = $"login-{Guid.NewGuid():N}@example.test";
        var registered = await Json(await client.PostAsJsonAsync("/api/auth/register", new { email, password = "DemoPassword37", displayName = "Имя" }));
        await Csrf(client);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/auth/logout", new { })).StatusCode);
        await Csrf(client);
        var loggedIn = await Json(await client.PostAsJsonAsync("/api/auth/login", new { email, password = "DemoPassword37" }));
        Assert.Equal(registered.GetProperty("id").GetString(), loggedIn.GetProperty("id").GetString());
        await Csrf(client);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/profile")).StatusCode);
    }

    [Fact]
    public async Task ProfileChangesPersistAndLogoutEndsSession()
    {
        using var client = Client();
        await Register(client);
        var result = await Json(await client.PutAsJsonAsync("/api/profile", new { displayName = "Новое имя" }));
        Assert.Equal("Новое имя", result.GetProperty("displayName").GetString());
        var me = await Json(await client.GetAsync("/api/auth/me"));
        Assert.Equal("Новое имя", me.GetProperty("displayName").GetString());
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/auth/logout", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task PriceAndOwnerCannotBeSpoofed()
    {
        using var client = Client();
        await Register(client);
        var id = await ResourceId(client);
        var quote = await Json(await client.PostAsJsonAsync("/api/bookings/quote", Request(id, hours: 2)));
        var (start, end) = Interval(hours: 2);
        var booking = await Json(await client.PostAsJsonAsync("/api/bookings", new
        {
            resourceId = id, startUtc = start, endUtc = end, totalKopecks = 1, userId = "someone-else", status = "Cancelled"
        }));
        Assert.Equal(quote.GetProperty("totalKopecks").GetInt64(), booking.GetProperty("totalKopecks").GetInt64());
        Assert.Equal("Confirmed", booking.GetProperty("status").GetString());
        var mine = await Json(await client.GetAsync("/api/bookings/my"));
        Assert.Equal(1, mine.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task ConcurrentRequestsCannotDoubleBook()
    {
        using var first = Client(); using var second = Client();
        await Register(first); await Register(second);
        var id = await ResourceId(first);
        var responses = await Task.WhenAll(
            first.PostAsJsonAsync("/api/bookings", Request(id)),
            second.PostAsJsonAsync("/api/bookings", Request(id)));
        Assert.Single(responses.Where(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Single(responses.Where(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task AdjacentIntervalsAllowedAndOverlapRejected()
    {
        using var client = Client(); await Register(client);
        var id = await ResourceId(client);
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/bookings", Request(id, 10))).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/bookings", Request(id, 11))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/bookings", Request(id, 10, 2))).StatusCode);
    }

    [Fact]
    public async Task OtherUsersCannotReadOrCancelBooking()
    {
        using var owner = Client(); using var stranger = Client();
        await Register(owner); await Register(stranger);
        var resource = await ResourceId(owner);
        var booking = await Json(await owner.PostAsJsonAsync("/api/bookings", Request(resource)));
        var id = booking.GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/api/bookings/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PostAsJsonAsync($"/api/bookings/{id}/cancel", new { })).StatusCode);
        var mine = await Json(await stranger.GetAsync("/api/bookings/my"));
        Assert.Equal(0, mine.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task CancellationReleasesSlotsAndIsIdempotent()
    {
        using var client = Client(); await Register(client);
        var resource = await ResourceId(client);
        var booking = await Json(await client.PostAsJsonAsync("/api/bookings", Request(resource)));
        var id = booking.GetProperty("id").GetInt32();
        for (var i = 0; i < 2; i++)
        {
            var cancelled = await Json(await client.PostAsJsonAsync($"/api/bookings/{id}/cancel", new { }));
            Assert.Equal("Cancelled", cancelled.GetProperty("status").GetString());
        }
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/bookings", Request(resource))).StatusCode);
    }

    [Theory]
    [InlineData(8, 1)]
    [InlineData(20, 2)]
    [InlineData(10, 9)]
    [InlineData(10, 0)]
    public async Task InvalidScheduleRejected(int hour, int duration)
    {
        using var client = Client(); await Register(client);
        var id = await ResourceId(client);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/bookings", Request(id, hour, duration))).StatusCode);
    }

    [Fact]
    public async Task PastAndNonAlignedAndTooDistantTimesRejected()
    {
        using var client = Client(); await Register(client);
        var id = await ResourceId(client);
        var (start, end) = Interval();
        foreach (var delta in new[] { TimeSpan.FromDays(-2), TimeSpan.FromMinutes(30), TimeSpan.FromDays(31) })
        {
            var response = await client.PostAsJsonAsync("/api/bookings", new { resourceId = id, startUtc = start + delta, endUtc = end + delta });
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
    }

    [Fact]
    public async Task StartedBookingCannotBeCancelledAndCompletedStatusIsComputed()
    {
        app.Clock.Now = Interval().Start.AddHours(-1);
        using var client = Client(); await Register(client);
        var resource = await ResourceId(client);
        var booking = await Json(await client.PostAsJsonAsync("/api/bookings", Request(resource)));
        var id = booking.GetProperty("id").GetInt32();
        var (start, end) = Interval();
        app.Clock.Now = start.AddMinutes(1);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync($"/api/bookings/{id}/cancel", new { })).StatusCode);
        app.Clock.Now = end;
        var completed = await Json(await client.GetAsync($"/api/bookings/{id}"));
        Assert.Equal("Completed", completed.GetProperty("status").GetString());
        Assert.False(completed.GetProperty("canCancel").GetBoolean());
    }

    [Fact]
    public async Task EarlierTodayAndSubMillisecondOffsetsAreRejected()
    {
        app.Clock.Now = Interval().Start.AddHours(-1);
        using var client = Client(); await Register(client);
        var resource = await ResourceId(client);
        var (start, end) = Interval();
        app.Clock.Now = start.AddMinutes(15);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/bookings", Request(resource))).StatusCode);
        app.Clock.Now = start.AddHours(-1);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/bookings", new
        {
            resourceId = resource, startUtc = start.AddTicks(1), endUtc = end.AddTicks(1)
        })).StatusCode);
    }

    public void Dispose() => app.Dispose();
}
