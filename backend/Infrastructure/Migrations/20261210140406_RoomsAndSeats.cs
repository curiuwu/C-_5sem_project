using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Coworking.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RoomsAndSeats : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // SQLite updates the existing foreign-key references when their tables and columns are renamed.
            migrationBuilder.RenameTable(name: "Spaces", newName: "Rooms");
            migrationBuilder.RenameTable(name: "AspNetUsers", newName: "Users");
            migrationBuilder.RenameTable(name: "AspNetRoles", newName: "Roles");
            migrationBuilder.RenameColumn(name: "SpaceId", table: "Resources", newName: "RoomId");

            migrationBuilder.DropIndex(name: "IX_Resources_SpaceId", table: "Resources");
            migrationBuilder.CreateIndex(name: "IX_Resources_RoomId", table: "Resources", column: "RoomId");

            migrationBuilder.AddColumn<int>(name: "SeatNumber", table: "Resources", type: "INTEGER", nullable: true);
            migrationBuilder.AddColumn<string>(name: "LegacyResourceName", table: "Bookings", type: "TEXT", nullable: true);

            migrationBuilder.CreateTable(
                name: "Event_Types",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Event_Types", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Extra_Services",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                    Description = table.Column<string>(type: "TEXT", nullable: false),
                    PriceKopecks = table.Column<long>(type: "INTEGER", nullable: false),
                    IsActive = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Extra_Services", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Notification_Channels",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Notification_Channels", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Room_Types",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Room_Types", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RoomTables",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    RoomId = table.Column<int>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                    X = table.Column<decimal>(type: "TEXT", nullable: false),
                    Y = table.Column<decimal>(type: "TEXT", nullable: false),
                    Width = table.Column<decimal>(type: "TEXT", nullable: false),
                    Height = table.Column<decimal>(type: "TEXT", nullable: false),
                    Rotation = table.Column<decimal>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoomTables", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RoomTables_Rooms_RoomId",
                        column: x => x.RoomId,
                        principalTable: "Rooms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Events",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    RoomId = table.Column<int>(type: "INTEGER", nullable: false),
                    EventTypeId = table.Column<int>(type: "INTEGER", nullable: false),
                    OrganizerId = table.Column<string>(type: "TEXT", nullable: true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 160, nullable: false),
                    Description = table.Column<string>(type: "TEXT", nullable: false),
                    StartUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    EndUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Events", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Events_Event_Types_EventTypeId",
                        column: x => x.EventTypeId,
                        principalTable: "Event_Types",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Events_Rooms_RoomId",
                        column: x => x.RoomId,
                        principalTable: "Rooms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Events_Users_OrganizerId",
                        column: x => x.OrganizerId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "Booking_Extras",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    BookingId = table.Column<int>(type: "INTEGER", nullable: false),
                    ExtraServiceId = table.Column<int>(type: "INTEGER", nullable: false),
                    Quantity = table.Column<int>(type: "INTEGER", nullable: false),
                    UnitPriceKopecks = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Booking_Extras", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Booking_Extras_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Booking_Extras_Extra_Services_ExtraServiceId",
                        column: x => x.ExtraServiceId,
                        principalTable: "Extra_Services",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Notifications",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    UserId = table.Column<string>(type: "TEXT", nullable: false),
                    NotificationChannelId = table.Column<int>(type: "INTEGER", nullable: false),
                    Title = table.Column<string>(type: "TEXT", nullable: false),
                    Body = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ReadUtc = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Notifications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Notifications_Notification_Channels_NotificationChannelId",
                        column: x => x.NotificationChannelId,
                        principalTable: "Notification_Channels",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Notifications_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Event_Registrations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    EventId = table.Column<int>(type: "INTEGER", nullable: false),
                    UserId = table.Column<string>(type: "TEXT", nullable: false),
                    RegisteredUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Event_Registrations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Event_Registrations_Events_EventId",
                        column: x => x.EventId,
                        principalTable: "Events",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Event_Registrations_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Reviews",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    UserId = table.Column<string>(type: "TEXT", nullable: false),
                    RoomId = table.Column<int>(type: "INTEGER", nullable: false),
                    BookingId = table.Column<int>(type: "INTEGER", nullable: true),
                    EventId = table.Column<int>(type: "INTEGER", nullable: true),
                    Rating = table.Column<int>(type: "INTEGER", nullable: false),
                    Comment = table.Column<string>(type: "TEXT", nullable: true),
                    CreatedUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Reviews", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Reviews_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Reviews_Events_EventId",
                        column: x => x.EventId,
                        principalTable: "Events",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Reviews_Rooms_RoomId",
                        column: x => x.RoomId,
                        principalTable: "Rooms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Reviews_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            // Preserve the API Kind column while normalizing its values into room types.
            // Nullable references can be added directly without rebuilding tables referenced by existing bookings.
            migrationBuilder.Sql("""
                ALTER TABLE "Rooms" ADD COLUMN "RoomTypeId" INTEGER
                CONSTRAINT "FK_Rooms_Room_Types_RoomTypeId" REFERENCES "Room_Types" ("Id") ON DELETE RESTRICT;
                """);
            migrationBuilder.Sql("""
                ALTER TABLE "Resources" ADD COLUMN "TableId" INTEGER
                CONSTRAINT "FK_Resources_RoomTables_TableId" REFERENCES "RoomTables" ("Id") ON DELETE RESTRICT;
                """);

            migrationBuilder.Sql("""
                INSERT INTO "Room_Types" ("Name") SELECT DISTINCT "Kind" FROM "Rooms";
                UPDATE "Rooms" SET "RoomTypeId" = (SELECT "Id" FROM "Room_Types" WHERE "Name" = "Rooms"."Kind");
                """);

            // Reuse each former desk ID for the table as well as for seat 1, so duplicate names do not affect the mapping.
            migrationBuilder.Sql("""
                INSERT INTO "RoomTables" ("Id", "RoomId", "Name", "X", "Y", "Width", "Height", "Rotation")
                SELECT r."Id", r."RoomId", r."Name", r."X", r."Y", r."Width", r."Height", r."Rotation"
                FROM "Resources" r JOIN "Rooms" room ON room."Id" = r."RoomId"
                WHERE room."Name" = 'Лофт' AND r."Kind" = 'Desk';

                UPDATE "Bookings"
                SET "LegacyResourceName" = (SELECT t."Name" FROM "RoomTables" t WHERE t."Id" = "Bookings"."ResourceId")
                WHERE "ResourceId" IN (SELECT "Id" FROM "RoomTables");

                UPDATE "Resources"
                SET "Capacity" = 1, "TableId" = "Id", "SeatNumber" = 1, "Name" = "Name" || ' · место 1'
                WHERE "Id" IN (SELECT "Id" FROM "RoomTables");

                INSERT INTO "Resources" ("RoomId", "Name", "Kind", "Capacity", "IsActive", "X", "Y", "Width", "Height", "Rotation", "TariffId", "TableId", "SeatNumber")
                SELECT r."RoomId", t."Name" || ' · место ' || n."Seat", r."Kind", r."Capacity", r."IsActive",
                       r."X", r."Y", r."Width", r."Height", r."Rotation", r."TariffId", r."TableId", n."Seat"
                FROM "Resources" r JOIN "RoomTables" t ON t."Id" = r."TableId"
                CROSS JOIN (SELECT 2 AS "Seat" UNION ALL SELECT 3 UNION ALL SELECT 4) n
                WHERE r."SeatNumber" = 1;

                INSERT INTO "BookingSlots" ("BookingId", "ResourceId", "StartUtc")
                SELECT s."BookingId", seat."Id", s."StartUtc"
                FROM "BookingSlots" s JOIN "Resources" original ON original."Id" = s."ResourceId"
                JOIN "Resources" seat ON seat."TableId" = original."TableId" AND seat."SeatNumber" BETWEEN 2 AND 4
                WHERE original."SeatNumber" = 1;

                UPDATE "Rooms"
                SET "Capacity" = (SELECT COUNT(*) FROM "Resources" WHERE "Resources"."RoomId" = "Rooms"."Id" AND "TableId" IS NOT NULL)
                WHERE "Id" IN (SELECT "RoomId" FROM "RoomTables");
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Resources_TableId_SeatNumber",
                table: "Resources",
                columns: new[] { "TableId", "SeatNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Rooms_RoomTypeId",
                table: "Rooms",
                column: "RoomTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_Booking_Extras_BookingId",
                table: "Booking_Extras",
                column: "BookingId");

            migrationBuilder.CreateIndex(
                name: "IX_Booking_Extras_ExtraServiceId",
                table: "Booking_Extras",
                column: "ExtraServiceId");

            migrationBuilder.CreateIndex(
                name: "IX_Event_Registrations_EventId_UserId",
                table: "Event_Registrations",
                columns: new[] { "EventId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Event_Registrations_UserId",
                table: "Event_Registrations",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_Events_EventTypeId",
                table: "Events",
                column: "EventTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_Events_OrganizerId",
                table: "Events",
                column: "OrganizerId");

            migrationBuilder.CreateIndex(
                name: "IX_Events_RoomId",
                table: "Events",
                column: "RoomId");

            migrationBuilder.CreateIndex(
                name: "IX_Notification_Channels_Name",
                table: "Notification_Channels",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_NotificationChannelId",
                table: "Notifications",
                column: "NotificationChannelId");

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_UserId",
                table: "Notifications",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_Reviews_BookingId",
                table: "Reviews",
                column: "BookingId");

            migrationBuilder.CreateIndex(
                name: "IX_Reviews_EventId",
                table: "Reviews",
                column: "EventId");

            migrationBuilder.CreateIndex(
                name: "IX_Reviews_RoomId",
                table: "Reviews",
                column: "RoomId");

            migrationBuilder.CreateIndex(
                name: "IX_Reviews_UserId",
                table: "Reviews",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_Room_Types_Name",
                table: "Room_Types",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RoomTables_RoomId",
                table: "RoomTables",
                column: "RoomId");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("Seat bookings cannot be converted back to whole-table bookings. Restore a database backup to return to the previous schema.");
        }
    }
}
