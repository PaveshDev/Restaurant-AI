using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RestaurantAI.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PersistBillCode : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BillCode",
                table: "Seating",
                type: "text",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Seating_TenantId_BillCode",
                table: "Seating",
                columns: new[] { "TenantId", "BillCode" },
                unique: true,
                filter: "\"ClosedUtc\" IS NULL AND \"BillCode\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Seating_TenantId_BillCode",
                table: "Seating");

            migrationBuilder.DropColumn(
                name: "BillCode",
                table: "Seating");
        }
    }
}
