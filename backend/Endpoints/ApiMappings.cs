using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;
using Coworking.Api.Application;
using Coworking.Api.Domain;
using Coworking.Api.Infrastructure;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Coworking.Api.Endpoints;

public static class ApiMappings
{
    public static void MapCoworkingApi(this WebApplication app)
    {
        var api = app.MapGroup("/api");
        api.MapGet("/health", async (CoworkingDbContext db, CancellationToken ct) =>
        {
            if (!await db.Database.CanConnectAsync(ct)) return Results.Problem("База данных недоступна.", statusCode: 503);
            return Results.Ok(new { status = "ok" });
        });
        api.MapGet("/settings", () => Results.Ok(BookingService.Settings));
        MapSpaceEndpoints(api);
        MapBookingEndpoints(api);
        MapAuthEndpoints(api);
        MapStaffEndpoints(api);
    }

    private static void MapSpaceEndpoints(RouteGroupBuilder api)
    {
        api.MapGet("/spaces", async (CoworkingDbContext db, string? search, string? kind, int? minCapacity, long? maxHourlyRateKopecks, string? amenity, string? sort, int? page, int? pageSize, CancellationToken ct) =>
        {
            var currentPage = Math.Max(1, page ?? 1);
            var take = Math.Clamp(pageSize ?? 12, 1, 50);
            IQueryable<Space> query = db.Spaces.AsNoTracking().Where(x => x.IsActive);
            if (kind is "OpenSpace" or "MeetingRoom") query = query.Where(x => x.Kind == kind);
            if (minCapacity is not null) query = query.Where(x => x.Capacity >= minCapacity);
            if (maxHourlyRateKopecks is not null) query = query.Where(x => x.Resources.Any(r => r.IsActive && r.Tariff != null && r.Tariff.HourlyRateKopecks <= maxHourlyRateKopecks));

            var searchTerms = CatalogTerms(search);
            var amenityTerms = CatalogTerms(amenity);
            if (searchTerms.Length > 0 || amenityTerms.Length > 0)
            {
                var candidates = await query.Select(x => new
                {
                    x.Id, x.Name, x.Kind, x.Description, x.AmenitiesJson,
                    ResourceNames = x.Resources.Where(r => r.IsActive).Select(r => r.Name).ToList()
                }).ToListAsync(ct);

                // SQLite's string search uses ASCII case folding, so match Cyrillic terms with .NET.
                var matchingIds = candidates.Where(x =>
                    CatalogMatches(searchTerms, $"{x.Name} {x.Description} {CatalogAliases(x.Kind)} {string.Join(' ', x.ResourceNames)}")
                    && (amenityTerms.Length == 0 || CatalogMatches(amenityTerms, string.Join(' ', JsonSerializer.Deserialize<string[]>(x.AmenitiesJson) ?? []))))
                    .Select(x => x.Id).ToArray();
                if (matchingIds.Length == 0) return Results.Ok(new PageResponse<SpaceResponse>([], 0, currentPage, take));
                query = query.Where(x => matchingIds.Contains(x.Id));
            }

            var total = await query.CountAsync(ct);
            var skip = (currentPage - 1L) * take;
            if (skip >= total) return Results.Ok(new PageResponse<SpaceResponse>([], total, currentPage, take));

            var ordered = sort switch
            {
                "priceAsc" => query.OrderBy(x => x.Resources.Where(r => r.IsActive && r.Tariff != null).Min(r => (long?)r.Tariff!.HourlyRateKopecks)),
                "priceDesc" => query.OrderByDescending(x => x.Resources.Where(r => r.IsActive && r.Tariff != null).Min(r => (long?)r.Tariff!.HourlyRateKopecks)),
                _ => query.OrderBy(x => x.Name)
            };
            var items = await ordered.ThenBy(x => x.Id).Skip((int)skip).Take(take)
                .Include(x => x.Resources).ThenInclude(x => x.Tariff)
                .Include(x => x.Resources).ThenInclude(x => x.Table)
                .ToListAsync(ct);
            return Results.Ok(new PageResponse<SpaceResponse>(items.Select(ToResponse).ToList(), total, currentPage, take));
        });
        api.MapGet("/spaces/{id:int}", async (int id, CoworkingDbContext db, CancellationToken ct) =>
        {
            var item = await db.Spaces.AsNoTracking().Include(x => x.Resources).ThenInclude(x => x.Tariff).Include(x => x.Resources).ThenInclude(x => x.Table).SingleOrDefaultAsync(x => x.Id == id && x.IsActive, ct);
            return item is null ? Results.NotFound() : Results.Ok(ToResponse(item));
        });
        api.MapGet("/spaces/{id:int}/map", async (int id, CoworkingDbContext db, CancellationToken ct) =>
        {
            var resources = await db.Resources.AsNoTracking().Include(x => x.Tariff).Include(x => x.Table).Where(x => x.RoomId == id && x.Room.IsActive).ToListAsync(ct);
            return resources.Count == 0 ? Results.NotFound() : Results.Ok(new { viewBox = "0 0 800 480", resources = resources.Select(ToResponse) });
        });
        api.MapGet("/availability", async (int spaceId, DateTimeOffset startUtc, DateTimeOffset endUtc, CoworkingDbContext db, BookingService bookings, CancellationToken ct) =>
        {
            var interval = bookings.ValidateInterval(startUtc, endUtc);
            var resources = await db.Resources.AsNoTracking().Where(x => x.RoomId == spaceId).ToListAsync(ct);
            if (resources.Count == 0) return Results.NotFound();
            var ids = resources.Where(x => x.IsActive).Select(x => x.Id).ToList();
            var occupied = await db.BookingSlots.AsNoTracking().Where(x => ids.Contains(x.ResourceId) && x.StartUtc >= interval.Start && x.StartUtc < interval.End).Select(x => x.ResourceId).Distinct().ToListAsync(ct);
            return Results.Ok(new { resources = resources.Select(x => new AvailabilityItem(x.Id, !x.IsActive ? "Unavailable" : occupied.Contains(x.Id) ? "Occupied" : "Available")) });
        });
    }

    private static string[] CatalogTerms(string? text) =>
        string.IsNullOrWhiteSpace(text) ? [] :
            Regex.Split(NormalizeCatalogText(text), @"[^\p{L}\p{N}]+").Where(term => term.Length > 0).ToArray();

    private static bool CatalogMatches(string[] terms, string text) =>
        terms.Length == 0 || terms.All(NormalizeCatalogText(text).Contains);

    private static string NormalizeCatalogText(string text) => text.Normalize().ToLowerInvariant().Replace('ё', 'е');

    private static string CatalogAliases(string kind) => kind switch
    {
        "MeetingRoom" => "переговорка переговорки переговорные переговорную переговорок комната комнаты комнату комнат зал залы встреча встречи meeting room",
        "OpenSpace" => "открытое пространство рабочее место рабочие места рабочих мест опенспейс open space",
        _ => ""
    };

    private static void MapBookingEndpoints(RouteGroupBuilder api)
    {
        api.MapPost("/bookings/quote", async (BookingRequest request, BookingService service, CancellationToken ct) => Results.Ok(await service.QuoteAsync(request, ct))).AddEndpointFilter<AntiforgeryFilter>();
        var protectedBookings = api.MapGroup("/bookings").RequireAuthorization();
        protectedBookings.MapPost("", async (BookingRequest request, BookingService service, ClaimsPrincipal user, CoworkingDbContext db, CancellationToken ct) =>
        {
            var booking = await service.CreateAsync(UserId(user), request, ct);
            await db.Entry(booking).Reference(x => x.Resource).LoadAsync(ct);
            await db.Entry(booking.Resource).Reference(x => x.Room).LoadAsync(ct);
            return Results.Created($"/api/bookings/{booking.Id}", ToResponse(booking, service));
        }).AddEndpointFilter<AntiforgeryFilter>();
        protectedBookings.MapGet("/my", async (ClaimsPrincipal user, CoworkingDbContext db, BookingService service, int? page, int? pageSize, CancellationToken ct) =>
        {
            var currentPage = Math.Max(1, page ?? 1); var take = Math.Clamp(pageSize ?? 20, 1, 50);
            var query = db.Bookings.AsNoTracking().Include(x => x.Resource).ThenInclude(x => x.Room).Where(x => x.UserId == UserId(user)).OrderByDescending(x => x.StartUtc);
            var total = await query.CountAsync(ct); var items = await query.Skip((currentPage - 1) * take).Take(take).ToListAsync(ct);
            return Results.Ok(new PageResponse<BookingResponse>(items.Select(x => ToResponse(x, service)).ToList(), total, currentPage, take));
        });
        protectedBookings.MapGet("/{id:int}", async (int id, ClaimsPrincipal user, CoworkingDbContext db, BookingService service, CancellationToken ct) =>
        {
            var item = await db.Bookings.AsNoTracking().Include(x => x.Resource).ThenInclude(x => x.Room).SingleOrDefaultAsync(x => x.Id == id && x.UserId == UserId(user), ct);
            return item is null ? Results.NotFound() : Results.Ok(ToResponse(item, service));
        });
        protectedBookings.MapPost("/{id:int}/cancel", async (int id, ClaimsPrincipal user, BookingService service, CoworkingDbContext db, CancellationToken ct) =>
        {
            var booking = await service.CancelAsync(id, UserId(user), ct);
            await db.Entry(booking).Reference(x => x.Resource).LoadAsync(ct); await db.Entry(booking.Resource).Reference(x => x.Room).LoadAsync(ct);
            return Results.Ok(ToResponse(booking, service));
        }).AddEndpointFilter<AntiforgeryFilter>();
    }

    private static void MapAuthEndpoints(RouteGroupBuilder api)
    {
        var auth = api.MapGroup("/auth");
        auth.MapGet("/csrf", (HttpContext context, IAntiforgery antiforgery) => Results.Ok(new { token = antiforgery.GetAndStoreTokens(context).RequestToken }));
        auth.MapGet("/me", async (ClaimsPrincipal user, UserManager<ApplicationUser> users) =>
        {
            var appUser = await users.GetUserAsync(user); return appUser is null ? Results.Unauthorized() : Results.Ok(await ToUser(appUser, users));
        }).RequireAuthorization();
        auth.MapPost("/register", async (RegisterRequest request, UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn, CoworkingDbContext db, CancellationToken ct) =>
        {
            if (request is null || string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password) || string.IsNullOrWhiteSpace(request.DisplayName) || request.DisplayName.Trim().Length > 100)
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["request"] = ["Укажите корректные email, пароль и имя."] });
            var user = new ApplicationUser { UserName = request.Email, Email = request.Email, DisplayName = request.DisplayName.Trim() };
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            var result = await users.CreateAsync(user, request.Password);
            if (!result.Succeeded) return Validation(result.Errors);
            var roleResult = await users.AddToRoleAsync(user, "Client");
            if (!roleResult.Succeeded) return Validation(roleResult.Errors);
            await transaction.CommitAsync(ct);
            await signIn.SignInAsync(user, false);
            return Results.Created("/api/profile", await ToUser(user, users));
        }).AddEndpointFilter<AntiforgeryFilter>();
        auth.MapPost("/login", async (LoginRequest request, SignInManager<ApplicationUser> signIn, UserManager<ApplicationUser> users,
            HttpContext context, IHostEnvironment environment) =>
        {
            if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrEmpty(request.Password))
                return Results.Problem("Неверный логин или пароль.", statusCode: 400);
            var identifier = request.Email.Trim();
            var user = identifier.Equals(LocalDemoAdmin.Login, StringComparison.OrdinalIgnoreCase)
                ? await users.FindByNameAsync(LocalDemoAdmin.Login)
                : await users.FindByEmailAsync(identifier);
            if (user is null ||
                user.Id == LocalDemoAdmin.Id && !LocalDemoAdmin.CanSignIn(context, environment) ||
                !(await signIn.CheckPasswordSignInAsync(user, request.Password, true)).Succeeded)
                return Results.Problem("Неверный логин или пароль.", statusCode: 400);
            await signIn.SignInAsync(user, false); return Results.Ok(await ToUser(user, users));
        }).RequireRateLimiting("login").AddEndpointFilter<AntiforgeryFilter>();
        auth.MapPost("/logout", async (SignInManager<ApplicationUser> signIn) => { await signIn.SignOutAsync(); return Results.NoContent(); }).RequireAuthorization().AddEndpointFilter<AntiforgeryFilter>();
        api.MapGet("/profile", async (ClaimsPrincipal user, UserManager<ApplicationUser> users) => Results.Ok(await ToUser((await users.GetUserAsync(user))!, users))).RequireAuthorization();
        api.MapPut("/profile", async (ProfileRequest request, ClaimsPrincipal principal, UserManager<ApplicationUser> users) =>
        {
            if (string.IsNullOrWhiteSpace(request.DisplayName) || request.DisplayName.Trim().Length > 100) return Results.ValidationProblem(new Dictionary<string, string[]> { ["displayName"] = ["Укажите имя длиной до 100 символов."] });
            var user = (await users.GetUserAsync(principal))!; user.DisplayName = request.DisplayName.Trim();
            var result = await users.UpdateAsync(user); return result.Succeeded ? Results.Ok(await ToUser(user, users)) : Validation(result.Errors);
        }).RequireAuthorization().AddEndpointFilter<AntiforgeryFilter>();
    }

    private static void MapStaffEndpoints(RouteGroupBuilder api)
    {
        var staff = api.MapGroup("/staff").RequireAuthorization("Staff");
        staff.MapGet("/bookings", async (CoworkingDbContext db, BookingService service, int? page, int? pageSize, CancellationToken ct) =>
        {
            var currentPage = Math.Max(1, page ?? 1); var take = Math.Clamp(pageSize ?? 20, 1, 50);
            var query = db.Bookings.AsNoTracking().Include(x => x.Resource).ThenInclude(x => x.Room).Include(x => x.User).OrderByDescending(x => x.StartUtc);
            var total = await query.CountAsync(ct); var items = await query.Skip((currentPage - 1) * take).Take(take).ToListAsync(ct);
            return Results.Ok(new PageResponse<StaffBookingResponse>(items.Select(x => ToStaffResponse(x, service)).ToList(), total, currentPage, take));
        });
        staff.MapPost("/bookings/{id:int}/cancel", async (int id, ClaimsPrincipal principal, BookingService service, CoworkingDbContext db, CancellationToken ct) =>
        {
            var booking = await service.CancelForStaffAsync(id, UserId(principal), ct);
            await db.Entry(booking).Reference(x => x.Resource).LoadAsync(ct); await db.Entry(booking.Resource).Reference(x => x.Room).LoadAsync(ct);
            return Results.Ok(ToResponse(booking, service));
        }).AddEndpointFilter<AntiforgeryFilter>();

        var admin = api.MapGroup("/admin").RequireAuthorization("Admin");
        admin.MapGet("/users", async (UserManager<ApplicationUser> users, int? page, int? pageSize, CancellationToken ct) =>
        {
            var currentPage = Math.Max(1, page ?? 1); var take = Math.Clamp(pageSize ?? 20, 1, 50);
            var query = users.Users.AsNoTracking().OrderBy(x => x.Email);
            var total = await query.CountAsync(ct); var items = await query.Skip((currentPage - 1) * take).Take(take).ToListAsync(ct);
            var responses = new List<UserResponse>(items.Count);
            foreach (var item in items) responses.Add(await ToUser(item, users));
            return Results.Ok(new PageResponse<UserResponse>(responses, total, currentPage, take));
        });
        admin.MapPut("/users/{id}/role", async (string id, RoleChangeRequest request, ClaimsPrincipal principal, UserManager<ApplicationUser> users, CoworkingDbContext db, CancellationToken ct) =>
        {
            if (request is null || request.Role is not ("Client" or "Moderator")) return Results.ValidationProblem(new Dictionary<string, string[]> { ["role"] = ["Допустимы только роли Client и Moderator."] });
            var callerId = UserId(principal);
            if (string.Equals(callerId, id, StringComparison.Ordinal)) return Results.Problem("Нельзя изменить собственную роль.", statusCode: StatusCodes.Status409Conflict);
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            var caller = await users.FindByIdAsync(callerId);
            if (caller is null || !await users.IsInRoleAsync(caller, "Admin"))
                return Results.Forbid();
            var target = await users.FindByIdAsync(id);
            if (target is null) return Results.NotFound();
            var current = await users.GetRolesAsync(target);
            if (current.Contains("Admin", StringComparer.Ordinal)) return Results.Problem("Роль администратора нельзя изменить через API.", statusCode: StatusCodes.Status409Conflict);
            var remove = current.Where(x => x is "Client" or "Moderator").ToArray();
            if (remove.Length > 0)
            {
                var removed = await users.RemoveFromRolesAsync(target, remove);
                if (!removed.Succeeded) return Validation(removed.Errors);
            }
            var added = await users.AddToRoleAsync(target, request.Role);
            if (!added.Succeeded) return Validation(added.Errors);
            await transaction.CommitAsync(ct);
            return Results.Ok(await ToUser(target, users));
        }).AddEndpointFilter<AntiforgeryFilter>();
    }

    private static SpaceResponse ToResponse(Space x) => new(x.Id, x.Name, x.Kind, x.Description, x.Capacity, JsonSerializer.Deserialize<string[]>(x.AmenitiesJson) ?? [], x.ImageUrl, x.Resources.Where(r => r.IsActive && r.Tariff is not null).Select(r => r.Tariff!.HourlyRateKopecks).DefaultIfEmpty().Min(), x.Resources.Select(ToResponse).ToList());
    private static ResourceResponse ToResponse(Resource x) => new(x.Id, x.RoomId, x.Name, x.Kind, x.Capacity, x.Tariff?.HourlyRateKopecks ?? 0, x.IsActive, x.X, x.Y, x.Width, x.Height, x.Rotation, x.TableId, x.Table?.Name, x.SeatNumber);
    private static BookingResponse ToResponse(Booking x, BookingService service) => new(x.Id, x.ResourceId, x.LegacyResourceName ?? x.Resource.Name, x.Resource.RoomId, x.Resource.Room.Name, x.StartUtc, x.EndUtc, x.TotalKopecks, service.DisplayStatus(x), service.CanCancel(x));
    private static StaffBookingResponse ToStaffResponse(Booking x, BookingService service) => new(x.Id, x.ResourceId, x.LegacyResourceName ?? x.Resource.Name, x.Resource.RoomId, x.Resource.Room.Name, x.StartUtc, x.EndUtc, x.TotalKopecks, service.DisplayStatus(x), service.CanCancel(x), x.User.DisplayName);
    private static async Task<UserResponse> ToUser(ApplicationUser user, UserManager<ApplicationUser> users)
    {
        var role = await users.IsInRoleAsync(user, "Admin") ? "Admin" : await users.IsInRoleAsync(user, "Moderator") ? "Moderator" : "Client";
        return new(user.Id, user.Email!, user.DisplayName, role);
    }
    private static string UserId(ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new UnauthorizedAccessException();
    private static IResult Validation(IEnumerable<IdentityError> errors) => Results.ValidationProblem(errors.GroupBy(x => x.Code).ToDictionary(x => x.Key, x => x.Select(e => e.Description).ToArray()));
}

public sealed class AntiforgeryFilter(IAntiforgery antiforgery) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        try { await antiforgery.ValidateRequestAsync(context.HttpContext); }
        catch (AntiforgeryValidationException) { return Results.Problem("Недействительный CSRF-токен.", statusCode: StatusCodes.Status400BadRequest); }
        return await next(context);
    }
}
