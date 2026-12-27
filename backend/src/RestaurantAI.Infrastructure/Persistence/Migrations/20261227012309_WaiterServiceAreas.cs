using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RestaurantAI.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class WaiterServiceAreas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ServiceArea",
                table: "users",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ServiceArea",
                table: "restaurant_tables",
                type: "text",
                nullable: true);
            migrationBuilder.Sql("""
                UPDATE restaurant_tables SET "ServiceArea" = initcap(split_part("Label", ' ', 1))
                WHERE "Label" ~* '^(Dining|Garden|Terrace|Window) ';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ServiceArea",
                table: "users");

            migrationBuilder.DropColumn(
                name: "ServiceArea",
                table: "restaurant_tables");
        }
    }
}
