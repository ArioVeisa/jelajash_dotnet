using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Jelajah.Api.Migrations
{
    /// <inheritdoc />
    public partial class SandboxFollowup : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsVerification",
                table: "Sessions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "HotelId",
                table: "Bookings",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "TravelDate",
                table: "Bookings",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "TravelEnd",
                table: "Bookings",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "EmailVerifiedAt",
                table: "Accounts",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "HotelReviews",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BookingId = table.Column<Guid>(type: "uuid", nullable: false),
                    HotelId = table.Column<string>(type: "text", nullable: false),
                    Rating = table.Column<int>(type: "integer", nullable: false),
                    Comment = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HotelReviews", x => x.Id);
                    table.ForeignKey(
                        name: "FK_HotelReviews_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HotelReviews_Hotels_HotelId",
                        column: x => x.HotelId,
                        principalTable: "Hotels",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SupportSettings",
                columns: table => new
                {
                    Id = table.Column<string>(type: "text", nullable: false),
                    SupportEmail = table.Column<string>(type: "text", nullable: false),
                    SupportMessage = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupportSettings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TrainSeats",
                columns: table => new
                {
                    Id = table.Column<string>(type: "text", nullable: false),
                    InventoryKey = table.Column<string>(type: "text", nullable: false),
                    Label = table.Column<string>(type: "text", nullable: false),
                    BookingId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TrainSeats", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TrainSeats_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_HotelReviews_BookingId",
                table: "HotelReviews",
                column: "BookingId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HotelReviews_HotelId_CreatedAt",
                table: "HotelReviews",
                columns: new[] { "HotelId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_TrainSeats_BookingId",
                table: "TrainSeats",
                column: "BookingId");

            migrationBuilder.CreateIndex(
                name: "IX_TrainSeats_InventoryKey",
                table: "TrainSeats",
                column: "InventoryKey");

            migrationBuilder.Sql("""
                UPDATE "Bookings" b SET "TravelDate" = i."Date"
                FROM "Inventory" i WHERE b."Product" = 'train' AND b."InventoryKeys" = i."Id";

                UPDATE "Bookings" b
                SET "TravelDate" = dates.first_day, "TravelEnd" = dates.last_day + 1, "HotelId" = r."HotelId"
                FROM "Rooms" r, (
                    SELECT b0."Id", min(i."Date") first_day, max(i."Date") last_day
                    FROM "Bookings" b0 JOIN "Inventory" i ON i."Id" = ANY(string_to_array(b0."InventoryKeys", ','))
                    WHERE b0."Product" = 'hotel' GROUP BY b0."Id"
                ) dates
                WHERE b."Id" = dates."Id" AND b."OfferId" = r."Id";

                INSERT INTO "TrainSeats" ("Id", "InventoryKey", "Label", "BookingId")
                SELECT stock_key || ':' || label, stock_key, label, booking_id FROM (
                    SELECT booking_id, stock_key, (seat_no / 4 + 1)::text || chr(65 + (seat_no % 4)::int) label
                    FROM (
                        SELECT b."Id" booking_id, i."Id" stock_key,
                               row_number() OVER (PARTITION BY i."Id" ORDER BY b."CreatedAt", b."Id", n) - 1 seat_no
                        FROM "Bookings" b JOIN "Inventory" i ON i."Id" = b."InventoryKeys"
                        CROSS JOIN LATERAL generate_series(1, b."Units") n
                        WHERE b."Product" = 'train' AND b."Status" IN ('PendingPayment','ConfirmationPending','Issued','CancelRequested')
                    ) occupied
                ) numbered;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "HotelReviews");

            migrationBuilder.DropTable(
                name: "SupportSettings");

            migrationBuilder.DropTable(
                name: "TrainSeats");

            migrationBuilder.DropColumn(
                name: "IsVerification",
                table: "Sessions");

            migrationBuilder.DropColumn(
                name: "HotelId",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "TravelDate",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "TravelEnd",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "EmailVerifiedAt",
                table: "Accounts");
        }
    }
}
