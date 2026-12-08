using Coworking.Api.Domain;
using Coworking.Api.Infrastructure;
using Microsoft.Data.Sqlite;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Coworking.Api.Application;

public sealed class BookingRuleException(string message, int status = StatusCodes.Status400BadRequest) : Exception(message)
{
    public int Status { get; } = status;
}

public sealed class BookingService(CoworkingDbContext db, TimeProvider timeProvider, UserManager<ApplicationUser> users)
{
    private static readonly TimeZoneInfo Moscow = ResolveMoscow();
    public static readonly SettingsResponse Settings = new("Europe/Moscow", "09:00", "21:00", 60, 60, 480, 30, "RUB");

    public async Task<QuoteResponse> QuoteAsync(BookingRequest request, CancellationToken ct)
    {
        var interval = ValidateInterval(request.StartUtc, request.EndUtc);
        var resource = await db.Resources.Include(x => x.Tariff).SingleOrDefaultAsync(x => x.Id == request.ResourceId && x.IsActive && x.Space.IsActive, ct)
            ?? throw new BookingRuleException("Ресурс недоступен.", StatusCodes.Status404NotFound);
        return new QuoteResponse(resource.Id, interval.Start, interval.End, checked(resource.Tariff!.HourlyRateKopecks * interval.Hours));
    }

    public async Task<Booking> CreateAsync(string userId, BookingRequest request, CancellationToken ct)
    {
        var interval = ValidateInterval(request.StartUtc, request.EndUtc);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var resource = await db.Resources.Include(x => x.Tariff).Include(x => x.Space)
            .SingleOrDefaultAsync(x => x.Id == request.ResourceId && x.IsActive && x.Space.IsActive, ct)
            ?? throw new BookingRuleException("Ресурс недоступен.", StatusCodes.Status404NotFound);
        var booking = new Booking { UserId = userId, ResourceId = resource.Id, StartUtc = interval.Start, EndUtc = interval.End, TotalKopecks = checked(resource.Tariff!.HourlyRateKopecks * interval.Hours) };
        db.Bookings.Add(booking);
        foreach (var slot in Slots(interval.Start, interval.Hours)) booking.Slots.Add(new BookingSlot { ResourceId = resource.Id, StartUtc = slot });
        try
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqliteException { SqliteErrorCode: 19 })
        {
            await transaction.RollbackAsync(ct);
            throw new BookingRuleException("Выбранное время уже занято. Обновите доступность.", StatusCodes.Status409Conflict);
        }
        return booking;
    }

    public Task<Booking> CancelAsync(int id, string? userId, CancellationToken ct) => CancelCoreAsync(id, userId, null, ct);

    public Task<Booking> CancelForStaffAsync(int id, string actorId, CancellationToken ct) => CancelCoreAsync(id, null, actorId, ct);

    private async Task<Booking> CancelCoreAsync(int id, string? userId, string? staffActorId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        if (staffActorId is not null)
        {
            var actor = await users.FindByIdAsync(staffActorId);
            if (actor is null || (!await users.IsInRoleAsync(actor, "Moderator") && !await users.IsInRoleAsync(actor, "Admin")))
                throw new BookingRuleException("Недостаточно прав.", StatusCodes.Status403Forbidden);
        }
        var bookings = db.Bookings.Include(x => x.Slots).Where(x => x.Id == id);
        if (userId is not null) bookings = bookings.Where(x => x.UserId == userId);
        var booking = await bookings.SingleOrDefaultAsync(ct)
            ?? throw new BookingRuleException("Бронирование не найдено.", StatusCodes.Status404NotFound);
        if (booking.Status == BookingStatuses.Cancelled) return booking;
        if (booking.StartUtc <= timeProvider.GetUtcNow().UtcDateTime)
            throw new BookingRuleException("Бронирование нельзя отменить после начала.", StatusCodes.Status409Conflict);
        booking.Status = BookingStatuses.Cancelled;
        db.BookingSlots.RemoveRange(booking.Slots);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return booking;
    }

    public (DateTime Start, DateTime End, int Hours) ValidateInterval(DateTimeOffset startValue, DateTimeOffset endValue)
    {
        var start = startValue.UtcDateTime;
        var end = endValue.UtcDateTime;
        if (end <= start) throw new BookingRuleException("Время окончания должно быть позже начала.");
        var localStart = TimeZoneInfo.ConvertTimeFromUtc(start, Moscow);
        var localEnd = TimeZoneInfo.ConvertTimeFromUtc(end, Moscow);
        var today = TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), Moscow).Date;
        if (start <= timeProvider.GetUtcNow().UtcDateTime || localStart.Date < today || localStart.Date > today.AddDays(Settings.AdvanceDays) || localStart.Date != localEnd.Date)
            throw new BookingRuleException("Дата находится вне доступного горизонта бронирования.");
        if (start.Ticks % TimeSpan.TicksPerHour != 0 || end.Ticks % TimeSpan.TicksPerHour != 0)
            throw new BookingRuleException("Время должно быть указано с шагом в один час.");
        if (localStart.TimeOfDay < TimeSpan.FromHours(9) || localEnd.TimeOfDay > TimeSpan.FromHours(21))
            throw new BookingRuleException("Бронирование доступно с 09:00 до 21:00 по Москве.");
        var hours = (int)(end - start).TotalHours;
        if (hours is < 1 or > 8 || end - start != TimeSpan.FromHours(hours)) throw new BookingRuleException("Длительность бронирования должна быть от 1 до 8 часов.");
        return (DateTime.SpecifyKind(start, DateTimeKind.Utc), DateTime.SpecifyKind(end, DateTimeKind.Utc), hours);
    }

    public static IEnumerable<DateTime> Slots(DateTime start, int hours) => Enumerable.Range(0, hours).Select(x => start.AddHours(x));
    public bool CanCancel(Booking booking) => booking.Status == BookingStatuses.Confirmed && booking.StartUtc > timeProvider.GetUtcNow().UtcDateTime;
    public string DisplayStatus(Booking booking) => booking.Status == BookingStatuses.Confirmed && booking.EndUtc <= timeProvider.GetUtcNow().UtcDateTime ? "Completed" : booking.Status;
    private static TimeZoneInfo ResolveMoscow()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("Europe/Moscow"); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.FindSystemTimeZoneById("Russian Standard Time"); }
    }
}
