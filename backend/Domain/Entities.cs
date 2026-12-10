using Microsoft.AspNetCore.Identity;

namespace Coworking.Api.Domain;

public sealed class ApplicationUser : IdentityUser
{
    public string DisplayName { get; set; } = string.Empty;
}

public sealed class Space
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty;
    public int? RoomTypeId { get; set; }
    public RoomType? RoomType { get; set; }
    public string Description { get; set; } = string.Empty;
    public int Capacity { get; set; }
    public string AmenitiesJson { get; set; } = "[]";
    public string ImageUrl { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public List<Resource> Resources { get; set; } = [];
    public List<RoomTable> Tables { get; set; } = [];
}

public sealed class RoomType { public int Id { get; set; } public string Name { get; set; } = string.Empty; public List<Space> Rooms { get; set; } = []; }
public sealed class RoomTable { public int Id { get; set; } public int RoomId { get; set; } public Space Room { get; set; } = null!; public string Name { get; set; } = string.Empty; public decimal X { get; set; } public decimal Y { get; set; } public decimal Width { get; set; } public decimal Height { get; set; } public decimal Rotation { get; set; } public List<Resource> Resources { get; set; } = []; }

public sealed class Resource
{
    public int Id { get; set; }
    public int RoomId { get; set; }
    public Space Room { get; set; } = null!;
    public string Name { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty;
    public int Capacity { get; set; }
    public bool IsActive { get; set; } = true;
    public decimal X { get; set; }
    public decimal Y { get; set; }
    public decimal Width { get; set; }
    public decimal Height { get; set; }
    public decimal Rotation { get; set; }
    public int TariffId { get; set; }
    public Tariff Tariff { get; set; } = null!;
    public int? TableId { get; set; }
    public RoomTable? Table { get; set; }
    public int? SeatNumber { get; set; }
    public List<Booking> Bookings { get; set; } = [];
}

public sealed class Tariff
{
    public int Id { get; set; }
    public long HourlyRateKopecks { get; set; }
    public List<Resource> Resources { get; set; } = [];
}

public sealed class Booking
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public ApplicationUser User { get; set; } = null!;
    public int ResourceId { get; set; }
    public Resource Resource { get; set; } = null!;
    public DateTime StartUtc { get; set; }
    public DateTime EndUtc { get; set; }
    public long TotalKopecks { get; set; }
    public string Status { get; set; } = BookingStatuses.Confirmed;
    public string? LegacyResourceName { get; set; }
    public List<BookingSlot> Slots { get; set; } = [];
}

public sealed class BookingSlot
{
    public int Id { get; set; }
    public int BookingId { get; set; }
    public Booking Booking { get; set; } = null!;
    public int ResourceId { get; set; }
    public DateTime StartUtc { get; set; }
}

public sealed class Review { public int Id { get; set; } public string UserId { get; set; } = string.Empty; public ApplicationUser User { get; set; } = null!; public int RoomId { get; set; } public Space Room { get; set; } = null!; public int? BookingId { get; set; } public Booking? Booking { get; set; } public int? EventId { get; set; } public CoworkingEvent? Event { get; set; } public int Rating { get; set; } public string? Comment { get; set; } public DateTime CreatedUtc { get; set; } }
public sealed class EventType { public int Id { get; set; } public string Name { get; set; } = string.Empty; public List<CoworkingEvent> Events { get; set; } = []; }
public sealed class CoworkingEvent { public int Id { get; set; } public int RoomId { get; set; } public Space Room { get; set; } = null!; public int EventTypeId { get; set; } public EventType EventType { get; set; } = null!; public string? OrganizerId { get; set; } public ApplicationUser? Organizer { get; set; } public string Name { get; set; } = string.Empty; public string Description { get; set; } = string.Empty; public DateTime StartUtc { get; set; } public DateTime EndUtc { get; set; } public List<EventRegistration> Registrations { get; set; } = []; }
public sealed class EventRegistration { public int Id { get; set; } public int EventId { get; set; } public CoworkingEvent Event { get; set; } = null!; public string UserId { get; set; } = string.Empty; public ApplicationUser User { get; set; } = null!; public DateTime RegisteredUtc { get; set; } }
public sealed class ExtraService { public int Id { get; set; } public string Name { get; set; } = string.Empty; public string Description { get; set; } = string.Empty; public long PriceKopecks { get; set; } public bool IsActive { get; set; } = true; public List<BookingExtra> BookingExtras { get; set; } = []; }
public sealed class BookingExtra { public int Id { get; set; } public int BookingId { get; set; } public Booking Booking { get; set; } = null!; public int ExtraServiceId { get; set; } public ExtraService ExtraService { get; set; } = null!; public int Quantity { get; set; } public long UnitPriceKopecks { get; set; } }
public sealed class NotificationChannel { public int Id { get; set; } public string Name { get; set; } = string.Empty; public List<Notification> Notifications { get; set; } = []; }
public sealed class Notification { public int Id { get; set; } public string UserId { get; set; } = string.Empty; public ApplicationUser User { get; set; } = null!; public int NotificationChannelId { get; set; } public NotificationChannel NotificationChannel { get; set; } = null!; public string Title { get; set; } = string.Empty; public string Body { get; set; } = string.Empty; public DateTime CreatedUtc { get; set; } public DateTime? ReadUtc { get; set; } }

public static class BookingStatuses
{
    public const string Confirmed = "Confirmed";
    public const string Cancelled = "Cancelled";
}
