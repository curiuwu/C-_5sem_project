using Coworking.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Coworking.Api.Infrastructure;

public static class DatabaseSeeder
{
    public static async Task SeedAsync(CoworkingDbContext db, CancellationToken ct = default)
    {
        if (await db.Spaces.AnyAsync(ct)) return;
        var spaces = new[]
        {
            Create("Лофт", "OpenSpace", "Светлое пространство для сосредоточенной работы.", 20, "[\"Wi-Fi\",\"Кофе\",\"Розетки\"]", "/images/loft.svg", "Стол", "Desk", 6, 500),
            Create("Фокус", "OpenSpace", "Тихая зона с отдельными рабочими местами.", 12, "[\"Wi-Fi\",\"Тишина\",\"Розетки\"]", "/images/focus.svg", "Место", "Desk", 4, 650),
            Create("Переговорная", "MeetingRoom", "Комната для встреч, звонков и презентаций.", 8, "[\"Экран\",\"Wi-Fi\",\"Доска\"]", "/images/meeting.svg", "Переговорная", "MeetingRoom", 2, 1500)
        };
        db.Spaces.AddRange(spaces);
        await db.SaveChangesAsync(ct);
    }

    private static Space Create(string name, string kind, string description, int capacity, string amenities, string image, string resourcePrefix, string resourceKind, int count, long rate)
    {
        var space = new Space { Name = name, Kind = kind, Description = description, Capacity = capacity, AmenitiesJson = amenities, ImageUrl = image };
        for (var i = 1; i <= count; i++)
        {
            var resource = new Resource { Name = $"{resourcePrefix} {i}", Kind = resourceKind, Capacity = resourceKind == "Desk" ? 1 : 8, X = 70 + (i - 1) % 3 * 210, Y = 70 + (i - 1) / 3 * 150, Width = 120, Height = 80, Rotation = 0 };
            resource.Tariff = new Tariff { HourlyRateKopecks = rate };
            space.Resources.Add(resource);
        }
        return space;
    }
}
