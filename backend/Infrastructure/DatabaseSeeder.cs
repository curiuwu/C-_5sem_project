using Coworking.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Coworking.Api.Infrastructure;

public static class DatabaseSeeder
{
    public static async Task SeedAsync(CoworkingDbContext db, CancellationToken ct = default)
    {
        if (await db.Spaces.AnyAsync(ct)) return;
        var open = new RoomType { Name = "OpenSpace" };
        var meeting = new RoomType { Name = "MeetingRoom" };
        var loft = new Space { Name = "Лофт", Kind = "OpenSpace", RoomType = open, Description = "Светлое пространство для сосредоточенной работы.", Capacity = 24, AmenitiesJson = "[\"Wi-Fi\",\"Кофе\",\"Розетки\"]", ImageUrl = "/images/loft.svg" };
        for (var tableNumber = 1; tableNumber <= 6; tableNumber++)
        {
            var table = new RoomTable { Name = $"Стол {tableNumber}", X = 70 + (tableNumber - 1) % 3 * 210, Y = 70 + (tableNumber - 1) / 3 * 150, Width = 120, Height = 80 };
            loft.Tables.Add(table);
            for (var seat = 1; seat <= 4; seat++)
                loft.Resources.Add(new Resource { Name = $"Стол {tableNumber} · место {seat}", Kind = "Desk", Capacity = 1, X = table.X, Y = table.Y, Width = table.Width, Height = table.Height, Table = table, SeatNumber = seat, Tariff = new Tariff { HourlyRateKopecks = 25_000 } });
        }
        db.Spaces.AddRange(loft,
            Create("Фокус", "OpenSpace", open, "Тихая зона с отдельными рабочими местами.", 12, "[\"Wi-Fi\",\"Тишина\",\"Розетки\"]", "/images/focus.svg", "Место", "Desk", 4, 35_000),
            Create("Переговорная", "MeetingRoom", meeting, "Комната для встреч, звонков и презентаций.", 8, "[\"Экран\",\"Wi-Fi\",\"Доска\"]", "/images/meeting.svg", "Переговорная", "MeetingRoom", 2, 120_000));
        await db.SaveChangesAsync(ct);
    }

    private static Space Create(string name, string kind, RoomType roomType, string description, int capacity, string amenities, string image, string resourcePrefix, string resourceKind, int count, long rate)
    {
        var space = new Space { Name = name, Kind = kind, RoomType = roomType, Description = description, Capacity = capacity, AmenitiesJson = amenities, ImageUrl = image };
        for (var i = 1; i <= count; i++)
        {
            var resource = new Resource { Name = $"{resourcePrefix} {i}", Kind = resourceKind, Capacity = resourceKind == "Desk" ? 1 : 8, X = 70 + (i - 1) % 3 * 210, Y = 70 + (i - 1) / 3 * 150, Width = 120, Height = 80, Rotation = 0 };
            resource.Tariff = new Tariff { HourlyRateKopecks = rate };
            space.Resources.Add(resource);
        }
        return space;
    }
}
