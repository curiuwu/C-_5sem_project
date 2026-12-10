using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Coworking.Api.Infrastructure.Migrations;

[DbContext(typeof(CoworkingDbContext))]
[Migration("20261210172800_UpdateRoomRates")]
public sealed class UpdateRoomRates : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => SetRates(migrationBuilder, 25_000, 35_000, 120_000);

    protected override void Down(MigrationBuilder migrationBuilder) => SetRates(migrationBuilder, 500, 650, 1_500);

    private static void SetRates(MigrationBuilder migrationBuilder, int loft, int focus, int meeting)
    {
        migrationBuilder.Sql($$"""
            UPDATE "Tariffs" SET "HourlyRateKopecks" = {{loft}}
            WHERE "Id" IN (SELECT r."TariffId" FROM "Resources" r JOIN "Rooms" room ON room."Id" = r."RoomId" WHERE room."Name" = 'Лофт');

            UPDATE "Tariffs" SET "HourlyRateKopecks" = {{focus}}
            WHERE "Id" IN (SELECT r."TariffId" FROM "Resources" r JOIN "Rooms" room ON room."Id" = r."RoomId" WHERE room."Name" = 'Фокус');

            UPDATE "Tariffs" SET "HourlyRateKopecks" = {{meeting}}
            WHERE "Id" IN (SELECT r."TariffId" FROM "Resources" r JOIN "Rooms" room ON room."Id" = r."RoomId" WHERE room."Name" = 'Переговорная');
            """);
    }
}
