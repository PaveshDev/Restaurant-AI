using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RestaurantAI.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DiningService : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "ServicePercent",
                table: "restaurants",
                type: "numeric",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "TaxPercent",
                table: "restaurants",
                type: "numeric",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateTime>(
                name: "AcknowledgedUtc",
                table: "Orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CollectedBy",
                table: "Orders",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "EnteredBy",
                table: "Orders",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LinkedBy",
                table: "Orders",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RefundedUtc",
                table: "Orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SeatingId",
                table: "Orders",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PairCode",
                table: "customer_visits",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PairedOrder",
                table: "customer_visits",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Benefit",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Title = table.Column<string>(type: "text", nullable: false),
                    Percent = table.Column<decimal>(type: "numeric", nullable: false),
                    FreeItem = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Benefit", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Bill",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SeatingId = table.Column<Guid>(type: "uuid", nullable: false),
                    ShiftId = table.Column<Guid>(type: "uuid", nullable: false),
                    Cashier = table.Column<Guid>(type: "uuid", nullable: false),
                    Cash = table.Column<decimal>(type: "numeric", nullable: false),
                    Card = table.Column<decimal>(type: "numeric", nullable: false),
                    Snapshot = table.Column<string>(type: "text", nullable: false),
                    RewardId = table.Column<Guid>(type: "uuid", nullable: true),
                    RefundShiftId = table.Column<Guid>(type: "uuid", nullable: true),
                    RefundedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    RefundedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RefundReason = table.Column<string>(type: "text", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Bill", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Seating",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TableId = table.Column<Guid>(type: "uuid", nullable: false),
                    WaiterId = table.Column<Guid>(type: "uuid", nullable: true),
                    RequestedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ClosedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Seating", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TillShift",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OpenedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    Opening = table.Column<decimal>(type: "numeric", nullable: false),
                    Counted = table.Column<decimal>(type: "numeric", nullable: true),
                    ClosedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    ClosedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TillShift", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Orders_TenantId_SeatingId",
                table: "Orders",
                columns: new[] { "TenantId", "SeatingId" });

            migrationBuilder.CreateIndex(
                name: "IX_customer_visits_TenantId_PairCode",
                table: "customer_visits",
                columns: new[] { "TenantId", "PairCode" });

            migrationBuilder.CreateIndex(
                name: "IX_Benefit_TenantId_Title",
                table: "Benefit",
                columns: new[] { "TenantId", "Title" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Bill_TenantId_SeatingId",
                table: "Bill",
                columns: new[] { "TenantId", "SeatingId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Seating_TenantId_TableId",
                table: "Seating",
                columns: new[] { "TenantId", "TableId" },
                unique: true,
                filter: "\"ClosedUtc\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_TillShift_TenantId",
                table: "TillShift",
                column: "TenantId",
                unique: true,
                filter: "\"ClosedUtc\" IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Benefit");

            migrationBuilder.DropTable(
                name: "Bill");

            migrationBuilder.DropTable(
                name: "Seating");

            migrationBuilder.DropTable(
                name: "TillShift");

            migrationBuilder.DropIndex(
                name: "IX_Orders_TenantId_SeatingId",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_customer_visits_TenantId_PairCode",
                table: "customer_visits");

            migrationBuilder.DropColumn(
                name: "ServicePercent",
                table: "restaurants");

            migrationBuilder.DropColumn(
                name: "TaxPercent",
                table: "restaurants");

            migrationBuilder.DropColumn(
                name: "AcknowledgedUtc",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "CollectedBy",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "EnteredBy",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "LinkedBy",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "RefundedUtc",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "SeatingId",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "PairCode",
                table: "customer_visits");

            migrationBuilder.DropColumn(
                name: "PairedOrder",
                table: "customer_visits");
        }
    }
}
