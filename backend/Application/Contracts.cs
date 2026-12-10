namespace Coworking.Api.Application;

public sealed record UserResponse(string Id, string Email, string DisplayName, string Role);
public sealed record ResourceResponse(int Id, int SpaceId, string Name, string Kind, int Capacity, long HourlyRateKopecks, bool IsActive, decimal X, decimal Y, decimal Width, decimal Height, decimal Rotation, int? TableId, string? TableName, int? SeatNumber);
public sealed record SpaceResponse(int Id, string Name, string Kind, string Description, int Capacity, string[] Amenities, string ImageUrl, long MinHourlyRateKopecks, IReadOnlyList<ResourceResponse> Resources);
public sealed record BookingResponse(int Id, int ResourceId, string ResourceName, int SpaceId, string SpaceName, DateTime StartUtc, DateTime EndUtc, long TotalKopecks, string Status, bool CanCancel);
public sealed record PageResponse<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);
public sealed record RegisterRequest(string Email, string Password, string DisplayName);
public sealed record LoginRequest(string Email, string Password);
public sealed record ProfileRequest(string DisplayName);
public sealed record BookingRequest(int ResourceId, DateTimeOffset StartUtc, DateTimeOffset EndUtc);
public sealed record QuoteResponse(int ResourceId, DateTime StartUtc, DateTime EndUtc, long TotalKopecks);
public sealed record AvailabilityItem(int ResourceId, string Status);
public sealed record SettingsResponse(string TimeZone, string OpensAt, string ClosesAt, int StepMinutes, int MinDurationMinutes, int MaxDurationMinutes, int AdvanceDays, string Currency);
public sealed record StaffBookingResponse(int Id, int ResourceId, string ResourceName, int SpaceId, string SpaceName, DateTime StartUtc, DateTime EndUtc, long TotalKopecks, string Status, bool CanCancel, string CustomerName);
public sealed record RoleChangeRequest(string Role);
