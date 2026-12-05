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
    public string Description { get; set; } = string.Empty;
    public int Capacity { get; set; }
    public string AmenitiesJson { get; set; } = "[]";
    public string ImageUrl { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public List<Resource> Resources { get; set; } = [];
}

public sealed class Resource
{
    public int Id { get; set; }
    public int SpaceId { get; set; }
    public Space Space { get; set; } = null!;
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

public static class BookingStatuses
{
    public const string Confirmed = "Confirmed";
    public const string Cancelled = "Cancelled";
}
